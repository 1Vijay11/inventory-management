using NLog;

namespace Blazor_Maui_Inventory_webapp.Services.Offline;

public class UserSession : IUserSession
{
	// The Preferences key that survives app restarts (a plain number, not secret, the token stays in SecureStorage).
	private const string UserIdPreferenceKey = "current_user_id";

	private readonly Logger _log;

	// 0 means "nobody known". A 32-bit int is read and written in one step, so other threads never see half a value.
	private volatile int _userId;

	public UserSession(LogService logService)
	{
		_log = logService.GetLogger(nameof(UserSession));

		// Pick up who was signed in last time, so the right cache opens straight away on app start (even offline).
		_userId = Preferences.Default.Get(UserIdPreferenceKey, 0);
	}

	// Turn the stored 0 into null so callers can write "if (UserId is null)" instead of remembering the magic number.
	public int? UserId => _userId > 0 ? _userId : null;

	public string CacheKey
	{
		get
		{
			var id = _userId;   // read once, so the check and the text always agree
			return id > 0 ? $"u{id}" : "none";
		}
	}

	public void SetUser(int userId)
	{
		if (userId <= 0 || userId == _userId) return;   // nonsense id, or nothing changed: do nothing

		_userId = userId;                                          // in memory first, so the very next call already sees it
		Preferences.Default.Set(UserIdPreferenceKey, userId);      // then on disk, so the next app start sees it too
		_log.Info("Current user is now {0}.", userId);
	}

	public void Clear()
	{
		if (_userId == 0) return;   // already nobody

		_userId = 0;
		Preferences.Default.Remove(UserIdPreferenceKey);
		_log.Info("Current user cleared.");
	}
}
