"""
F5d (audit W4): every error reply from /api/ has the same shape: {"error": "<a sentence>", "code": "<a short word>"} plus whatever
extra keys that reply already had (status, resend_in, attempts_left, challenge_token, email_hint...).

Why a renderer: the API has hundreds of hand-written `Response({"error": "..."}, status=400)` lines. Editing each one to add a `code`
would be a huge change in a 3,500-line file. A renderer is the one place every reply passes through just before it becomes JSON,
so it can add the missing `code` in ~10 lines. It never touches a successful (2xx) reply, and never changes a key that exists.

The app ignores keys it doesn't know (System.Text.Json skips unknown properties), and it reacts to errors by their STATUS NUMBER, so
adding `code` changes nothing for it (checked in audit/06-fix-plan.md, "F5d REVISED").
"""
from rest_framework.renderers import JSONRenderer


# The default `code` for an error reply that has no `status` word of its own. The same words DRF's own exceptions use.
DEFAULT_CODES = {
    400: "bad_request",
    401: "not_authenticated",
    403: "forbidden",
    404: "not_found",
    405: "method_not_allowed",
    409: "conflict",
    415: "unsupported_media_type",
    429: "throttled",
}


def default_code_for_status(status_code):
    """The `code` word for an HTTP status number (used here and by api_exception_handler / error_views)."""
    if status_code in DEFAULT_CODES:
        return DEFAULT_CODES[status_code]
    if status_code >= 500:
        return "server_error"
    return "error"


class ErrorCodeJSONRenderer(JSONRenderer):
    """Like DRF's normal JSON renderer, but an error reply that has an `error` and no `code` gets a `code`."""

    def render(self, data, accepted_media_type=None, renderer_context=None):
        response = (renderer_context or {}).get("response")

        is_error = response is not None and response.status_code >= 400
        if is_error and isinstance(data, dict) and "error" in data and "code" not in data:
            data = dict(data)   # a copy: never change the view's own dict
            # A reply that already says WHAT happened with a `status` word (not_activated, terms_required, account_deleted,
            # locked_out, start_again...) keeps that word as its code. Everything else gets the default for its HTTP status.
            status_word = data.get("status")
            if isinstance(status_word, str) and status_word != "":
                data["code"] = status_word
            else:
                data["code"] = default_code_for_status(response.status_code)

        return super().render(data, accepted_media_type, renderer_context)
