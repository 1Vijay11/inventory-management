from functools import wraps

from django.db import IntegrityError, transaction
from rest_framework.response import Response

from .models import ProcessedRequest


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

        # Seen this key before? Replay the saved answer and do nothing else
        previous = ProcessedRequest.objects.filter(user=request.user, key=key).first()
        if previous:
            print(f"Idempotency: replaying saved response for key {key}")   # TEMP DEBUG
            return Response(previous.response_body, status=previous.status_code)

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
                return Response(previous.response_body, status=previous.status_code)
            raise

        return response

    return wrapper