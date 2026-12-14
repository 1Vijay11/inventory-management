using Blazor_Maui_Inventory_webapp.Auth;
using Blazor_Maui_Inventory_webapp.Http;
using Blazor_Maui_Inventory_webapp.Services.Settings;
using Microsoft.Extensions.Logging;
using NLog.Extensions.Logging;

namespace Blazor_Maui_Inventory_webapp
{
	public static class MauiProgram
	{
		public static MauiApp CreateMauiApp()
		{
#if DEBUG && WINDOWS
			// Phase 2 (DS-tools): debug builds on Windows open the page for Claude / Playwright on port 9222, so the real screens
			// can be looked at, clicked and checked (claude-notes/app-v2/minitests/p2/uicheck). It must be set BEFORE the web view
			// starts. Debug only: a Release build never has it. WebView2 binds the port to 127.0.0.1, so nothing outside this PC
			// can connect.
			Environment.SetEnvironmentVariable("WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS", "--remote-debugging-port=9222");
#endif

			var builder = MauiApp.CreateBuilder();
			builder
				.UseMauiApp<App>()
				.ConfigureFonts(fonts =>
				{
					fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				});
			builder.Services.AddMauiBlazorWebView();

			// Build LogService up front (not just registered for later DI resolution) so NLog is
			// configured, and the unhandled-exception hooks below are wired, before anything else
			// in the app gets a chance to run. Registering this exact instance means every other
			// service that asks for LogService via DI gets the same one.
			var logService = new LogService();
			builder.Services.AddSingleton(logService);

			var startupLog = logService.GetLogger("Startup");
			startupLog.Info("App starting up.");
			// Catches anything that slips past every try/catch in the app — the last line of
			// defense so an unhandled exception at least gets logged before the app goes down,
			// instead of failing silently.
			AppDomain.CurrentDomain.UnhandledException += (sender, args) =>
			{
				startupLog.Fatal(args.ExceptionObject as Exception, "Unhandled exception. IsTerminating={0}", args.IsTerminating);
			};

			// Catches exceptions thrown by fire-and-forget Tasks that nobody awaited — these
			// otherwise fail completely silently.
			TaskScheduler.UnobservedTaskException += (sender, args) =>
			{
				startupLog.Error(args.Exception, "Unobserved task exception.");
				args.SetObserved();
			};

			builder.Services.AddSingleton<ITokenStore, SecureTokenStore>();
			builder.Services.AddSingleton<SessionEvents>();   // "the token was rejected" noticeboard (AuthHeaderHandler -> MainLayout)

			builder.Services.AddSingleton(sp =>
			{
				var tokenStore = sp.GetRequiredService<ITokenStore>();
				var sessionEvents = sp.GetRequiredService<SessionEvents>();
				var handler = new AuthHeaderHandler(tokenStore, sessionEvents, logService) { InnerHandler = new HttpClientHandler() };
				return new HttpClient(handler) { BaseAddress = new Uri(ApiConfig.BaseUrl) };
			});

			builder.Services.AddSingleton<IAuthService, AuthService>();
			builder.Services.AddSingleton<IAccountService, AccountService>();   // A9: Account page (devices, later passwords + delete)
			builder.Services.AddSingleton<ILegalDocumentService, LegalDocumentService>();   // the Terms / Privacy Policy shown inside the app (+ offline copy)
			builder.Services.AddSingleton<IProductService, ProductService>();
			builder.Services.AddSingleton<ICategoryService, CategoryService>();
			builder.Services.AddSingleton<IAccountSettingsService, AccountSettingsService>();   // DATA-4
			builder.Services.AddSingleton<ILayoutProfileService, LayoutProfileService>();       // DATA-4
			builder.Services.AddScoped<IThemeService, ThemeService>();   // Phase 2: Scoped because it needs IJSRuntime (see ThemeService)
			builder.Services.AddScoped<IHapticService, HapticService>(); // Phase 2: Scoped because it reads ThemeService (reduce motion)
			builder.Services.AddScoped<IToastService, ToastService>();   // Phase 2: one toast list for the app window (ToastHost in MainLayout draws it)
			builder.Services.AddSingleton<IFieldService, FieldService>();                       // DATA-2: product fields
			builder.Services.AddSingleton<ISubCategoryService, SubCategoryService>();
			builder.Services.AddSingleton<IAppStateService, AppStateService>();
			builder.Services.AddSingleton<PendingPageMessage>();
			builder.Services.AddSingleton<ITemporaryFilterService, TemporaryFilterService>();
			builder.Services.AddSingleton<IUserSession, UserSession>();   // must exist before the services that need to know the user
			builder.Services.AddSingleton<ILocalDatabaseService, LocalDatabaseService>();
			builder.Services.AddSingleton<IImageCacheService, ImageCacheService>();
			builder.Services.AddSingleton<IPendingFileService, PendingFileService>();   // pattern files waiting to upload
			builder.Services.AddSingleton<IOutboxService, OutboxService>();
			builder.Services.AddSingleton<ICacheMaintenanceService, CacheMaintenanceService>();   // edits cached product rows when categories change
			builder.Services.AddSingleton<IMarketService, MarketService>();   // markets, stock snapshots, expenses
			builder.Services.AddSingleton<ISaleService, SaleService>();       // sales, sale items, the phone-only cart
			builder.Services.AddSingleton<MarketSyncSteps>();                 // the market half of the sync engine
			builder.Services.AddSingleton<ISyncEngine, SyncEngine>();
			// Bridges Microsoft.Extensions.Logging into the same NLog/Logasmic pipeline as
			// everything else. Blazor's own render pipeline (BlazorWebView) catches some
			// exceptions internally before they ever reach AppDomain.UnhandledException or a
			// C# try/catch — that's what the "An unhandled error has occurred" banner is. Blazor
			// exposes no event for that, but it does log it through Microsoft.Extensions.Logging
			// under the "Microsoft.AspNetCore.Components.WebView" / "Microsoft.AspNetCore.Components"
			// categories, so turning those categories up lets NLog actually capture what Blazor
			// is catching, instead of it vanishing silently.
			builder.Logging.AddNLog();
			builder.Logging.AddFilter("Microsoft.AspNetCore.Components.WebView", LogLevel.Trace);
			builder.Logging.AddFilter("Microsoft.AspNetCore.Components", LogLevel.Debug);
#if DEBUG
			builder.Services.AddBlazorWebViewDeveloperTools();
			builder.Logging.AddDebug();
#endif

			return builder.Build();
		}
	}
}
