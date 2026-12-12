"""
G-e: our own middleware. (Middleware = code Django runs around EVERY request, listed in settings.MIDDLEWARE.)
"""
from inventory.cleanup import start_daily_cleanup_if_due


class DailyCleanupMiddleware:
    """
    After each request, asks "is the daily clean-up due?". Almost always the answer is "no" without even
    touching the database (see start_daily_cleanup_if_due). Once a day it starts the clean-up in the background.
    Why here and not a Render cron job: a cron job costs money and is one more thing to set up; the server
    is getting requests anyway.
    """

    def __init__(self, get_response):
        self.get_response = get_response   # Django hands us "the rest of the chain" once, when the server starts

    def __call__(self, request):
        response = self.get_response(request)   # 1. let the request happen normally first
        start_daily_cleanup_if_due()             # 2. then the cheap check (the clean-up itself runs in a thread)
        return response
