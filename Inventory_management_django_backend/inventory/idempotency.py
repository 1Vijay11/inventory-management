import uuid
from functools import wraps

from django.db import IntegrityError, transaction
from rest_framework.response import Response

from .models import ProcessedRequest


# F10a: the longest key we accept. The key column is 64 characters, and a normal UUID is 36.
MAX_KEY_LENGTH = 64


def is_valid_request_id(key):
    """
    F10a: an Idempotency-Key must be short and look like a UUID (the app sends Guid.NewGuid(), e.g. "3f2b9c1e-....").
    Anything else (random text, a huge string) is refused before we look anything up or save anything.
    """
    if len(key) > MAX_KEY_LENGTH:
        return False

    try:
        uuid.UUID(key)     # raises ValueError if the text isn't a UUID
    except ValueError:
        return False

    return True


def answer_from_saved(previous, request):
    """
    F10a: we already have a saved reply for this key. Only replay it if it was for THIS endpoint.

    Same key on a different endpoint = the key was reused for something else (an app bug, or a hand-made request).
    Replaying would answer "category made" to a "make a subcategory" request, and the subcategory would silently never
    be made. So refuse it instead, and do nothing.

    Comparing the path is enough because every @idempotent view accepts only ONE method (POST, PUT or DELETE), and DRF
    answers a wrong method with 405 before this code runs. If a view ever accepts two methods on one path, the method
    must be saved and compared too.
    """
    if previous.path != request.path:
        return Response(
            {"error": "This request id was already used for something else.", "code": "request_id_reused"},
            status=422,
        )

    return Response(previous.response_body, status=previous.status_code)


def idempotent(view_func):
    """
    Wrap a mutating API view so a repeated Idempotency-Key is answered
    with the saved response instead of doing the work again.
    """
    @wraps(view_func)
    def wrapper(request, *args, **kwargs):
        key = request.headers.get("Idempotency-Key")

        # No key sent (e.g. the web UI), so behave exactly as before
        if not key:
            return view_func(request, *args, **kwargs)

        # F10a: a key that isn't a UUID is refused before anything is done
        if not is_valid_request_id(key):
            return Response({"error": "This request id isn't valid.", "code": "invalid_request_id"}, status=400)

        # Seen this key before? Replay the saved answer (if it's for this endpoint) and do nothing else
        previous = ProcessedRequest.objects.filter(user=request.user, key=key).first()
        if previous:
            return answer_from_saved(previous, request)

        try:
            # Do the work and save the key in ONE transaction: both happen or neither does
            with transaction.atomic():
                response = view_func(request, *args, **kwargs)
                if 200 <= response.status_code < 300:   # only remember successes
                    ProcessedRequest.objects.create(
                        user=request.user,
                        key=key,
                        path=request.path,
                        status_code=response.status_code,
                        response_body=getattr(response, "data", None),
                    )
        except IntegrityError:
            # Two identical requests raced. The other one won, so undo ours and replay its answer
            previous = ProcessedRequest.objects.filter(user=request.user, key=key).first()
            if previous:
                return answer_from_saved(previous, request)
            raise

        # F5x: the view said "no" (400, 404...). If that "no" is only because the SAME request just won a race ("already
        # exists", "SKU taken": the winner saved the thing a moment before our check), the winner's answer is now stored under
        # this key, because the winner saves the thing and the key in ONE transaction. So look again and replay it.
        # Without this a retry that raced its own first attempt got a 400 instead of the saved 201 (found in F5b / F5x).
        if not (200 <= response.status_code < 300):
            previous = ProcessedRequest.objects.filter(user=request.user, key=key).first()
            if previous:
                return answer_from_saved(previous, request)

        return response

    return wrapper
