"""
A10j: a logging filter that blanks out secrets before a log line is written anywhere.
Settings attach it to every log handler (LOGGING in settings.py), so even a careless log line like
    logger.warning(f"bad request: {request.data}")
comes out as  ... 'password': '***' ...  instead of showing the password.
"""
import logging
import re

# The names whose VALUES must never appear in a log. \b = "start of a word", so "status_code" doesn't count as "code".
SECRET_NAMES = r"password|new_password|current_password|code_verifier|code|token|challenge_token|link_ticket|secret|state|nonce"

# Matches   password=abc   password: abc   'password': 'abc'   "token": "abc"   and keeps everything up to the value.
SECRET_PATTERN = re.compile(
    r"""(\b(?:""" + SECRET_NAMES + r""")\b['"]?\s*[:=]\s*['"]?)([^'"\s,&}]+)""",
    re.IGNORECASE,
)


class BlankSecretsFilter(logging.Filter):
    def filter(self, record):
        # Step 1: build the final message text (fills in any %s values)
        message = record.getMessage()

        # Step 2: replace each secret's value with ***, keeping the name so the line still makes sense
        cleaned = SECRET_PATTERN.sub(r"\1***", message)

        # Step 3: store the cleaned text as the whole message (args=None so it isn't filled in a second time)
        record.msg = cleaned
        record.args = None
        return True   # True = still write the line (just cleaned)
