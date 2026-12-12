"""
T-OPS-2 (F12): after a full run, look through the logs for secrets that must never be written there.

Usage (from this folder, after the other scripts ran):
    python t_logscan.py <server-log-file> [<app-log-file>]

<server-log-file> = everything the audit server printed (start it with its output sent to a file).
<app-log-file>    = optional, the Windows app's log (read only), e.g.
                    %LOCALAPPDATA%\\User Name\\com.companyname.blazor_maui_inventory_webapp\\Data\\logs\\app.log

What counts as a secret:
  1. every password the audit scripts use (found by reading the scripts themselves, so new ones are picked up automatically)
  2. every 6-digit code that was emailed during the run (read from ./emails/)
  3. anything shaped like a sign-in token: "Token <long>" or a bare 64-character hex string (knox tokens are 64 hex characters)
  4. a long value right after the words challenge_token / ticket / verifier / password

Expected on the server log: 0 hits, EXCEPT the Google callback address. Google sends `state` and its own one-time `code` in the
address (that's how OAuth works), and runserver prints every address. Both work once and expire in minutes; they're listed as
INFO, not as a failure. (In production: W13 says to keep access logs short.)
"""
import glob
import os
import re
import sys

import lib

HERE = os.path.dirname(os.path.abspath(__file__))


def passwords_used_by_scripts():
    """Every string in the audit scripts that looks like a password: 10+ characters with a capital, a lowercase letter,
    a number and a special character (the app's own password rules)."""
    found = set()
    for path in glob.glob(os.path.join(HERE, "*.py")):
        if os.path.basename(path) == "t_logscan.py":
            continue
        text = open(path, encoding="utf-8", errors="replace").read()
        for literal in re.findall(r"[\"']([^\"'\s]{10,128})[\"']", text):
            has_upper = re.search(r"[A-Z]", literal)
            has_lower = re.search(r"[a-z]", literal)
            has_digit = re.search(r"[0-9]", literal)
            has_special = re.search(r"[^A-Za-z0-9]", literal)
            if has_upper and has_lower and has_digit and has_special:
                found.add(literal)
    return found


def codes_emailed_during_run():
    """Every 6-digit code found in the emails the audit server wrote to ./emails/."""
    codes = set()
    for message in lib._all_messages():
        code = lib.code_in(message)
        if code:
            codes.add(code)
    return codes


def is_google_callback_line(line):
    return "/api/google/callback/" in line


def scan(label, path, passwords, codes):
    """Returns (number of real hits, number of Google-callback INFO lines). Prints each hit with its line number."""
    if not os.path.exists(path):
        print(f"  {label}: file not found: {path}")
        return 1, 0
    lines = open(path, encoding="utf-8", errors="replace").read().splitlines()
    hits = 0
    callback_lines = 0
    for number, line in enumerate(lines, start=1):
        reasons = []
        for password in passwords:
            if password in line:
                reasons.append("a script password")
        for code in codes:
            if re.search(rf"\b{code}\b", line):
                reasons.append(f"emailed code {code}")
        if re.search(r"Token [A-Za-z0-9]{20,}", line):
            reasons.append("Token header")
        if re.search(r"\b[0-9a-f]{64}\b", line):
            reasons.append("64-hex token shape")
        if re.search(r"(challenge_token|ticket|verifier|password)[\"']?\s*[:=]\s*[\"']?[A-Za-z0-9_\-]{12,}", line, re.IGNORECASE):
            reasons.append("secret-named value")
        if not reasons:
            continue
        if is_google_callback_line(line):
            callback_lines += 1
            continue
        hits += 1
        print(f"  {label} line {number}: {', '.join(sorted(set(reasons)))}: {line[:160]}")
    print(f"  {label}: {len(lines)} lines, {hits} hits, {callback_lines} Google-callback lines (INFO)")
    return hits, callback_lines


def main():
    if len(sys.argv) < 2:
        print(__doc__)
        sys.exit(2)
    server_log = sys.argv[1]
    app_log = sys.argv[2] if len(sys.argv) > 2 else None

    passwords = passwords_used_by_scripts()
    codes = codes_emailed_during_run()
    print(f"Looking for {len(passwords)} script passwords, {len(codes)} emailed codes, and token-shaped strings.")

    server_hits, callbacks = scan("server log", server_log, passwords, codes)
    lib.record("T-OPS-2", "PASS" if server_hits == 0 else "FAIL",
               f"server log: {server_hits} secrets found; {callbacks} Google callback lines carry OAuth state/code (one-time, expected)")

    if app_log:
        app_hits, _ = scan("app log", app_log, passwords, codes)
        lib.record("T-OPS-2b", "PASS" if app_hits == 0 else "FAIL", f"Windows app log: {app_hits} secrets found")


if __name__ == "__main__":
    main()
