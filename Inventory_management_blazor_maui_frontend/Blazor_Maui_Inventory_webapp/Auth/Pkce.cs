using System.Security.Cryptography;
using System.Text;

namespace Blazor_Maui_Inventory_webapp.Auth;

/// <summary>
/// Makes the random secrets for Google sign-in.
/// verifier  = a secret that never leaves this app's memory
/// challenge = the verifier's "fingerprint" (SHA-256), safe to send out at the start
/// At the end, the app proves it's the same app by sending the real verifier: the server checks it matches the fingerprint.
/// </summary>
public static class Pkce
{
	public static string CreateVerifier()
	{
		// 32 truly random bytes → 43 characters of text
		byte[] randomBytes = RandomNumberGenerator.GetBytes(32);
		return ToBase64Url(randomBytes);
	}

	public static string ChallengeFor(string verifier)
	{
		// SHA-256 of the verifier: the same verifier always gives the same fingerprint, but you can't go backwards
		byte[] hash = SHA256.HashData(Encoding.ASCII.GetBytes(verifier));
		return ToBase64Url(hash);
	}

	public static string CreateState()
	{
		// A random value the server hands back unchanged, so we know the answer belongs to OUR sign-in
		return ToBase64Url(RandomNumberGenerator.GetBytes(16));
	}

	// "Base64url" = normal Base64 made safe for web addresses: no '=' at the end, '+' becomes '-', '/' becomes '_'.
	// Python's base64.urlsafe_b64encode(...).rstrip("=") on the server does the exact same thing.
	private static string ToBase64Url(byte[] bytes)
	{
		string text = Convert.ToBase64String(bytes);
		text = text.TrimEnd('=');
		text = text.Replace('+', '-');
		text = text.Replace('/', '_');
		return text;
	}
}