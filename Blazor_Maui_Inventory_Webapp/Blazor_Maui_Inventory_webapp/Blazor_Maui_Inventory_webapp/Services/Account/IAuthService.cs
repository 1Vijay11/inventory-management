namespace Blazor_Maui_Inventory_webapp.Services.Account;

public interface IAuthService
{
	Task<(bool Success, string? ErrorMessage)> LoginAsync(string username, string password);
	Task<(bool Success, string? ErrorMessage)> SignupAsync(string username, string email, string password, string passwordConfirm);

	Task LogoutAsync();
}
