using Microsoft.Extensions.Logging;
using ShipFlow.Mobile.Core.LocalDb;
using ShipFlow.Mobile.Core.Services;
using ShipFlow.Mobile.Core.ViewModels;
using ShipFlow.Mobile.Services;
using ShipFlow.Mobile.Views;

namespace ShipFlow.Mobile;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

#if DEBUG
        builder.Logging.AddDebug();
#endif

        var dbPath = Path.Combine(FileSystem.AppDataDirectory, "shipflow_mobile.db3");
        builder.Services.AddSingleton(new MobileDatabase(dbPath));
        builder.Services.AddSingleton<HttpClient>();

        builder.Services.AddSingleton<ISecureTokenStore, MauiSecureTokenStore>();
        builder.Services.AddSingleton<IConnectivityService, MauiConnectivityService>();
        builder.Services.AddSingleton<IDeviceCapabilityService, MauiDeviceCapabilityService>();
        builder.Services.AddSingleton<INavigationService, MauiNavigationService>();
        builder.Services.AddSingleton<MobileLocalizationService>();
        builder.Services.AddSingleton<IMobileApiClient, MobileApiClient>();
        builder.Services.AddSingleton<OfflineSyncEngine>();

        builder.Services.AddTransient<SplashViewModel>();
        builder.Services.AddTransient<LoginViewModel>();
        builder.Services.AddTransient<DashboardViewModel>();
        builder.Services.AddTransient<ProfileSettingsViewModel>();
        builder.Services.AddTransient<PickupsViewModel>();
        builder.Services.AddTransient<PickupDetailsViewModel>();
        builder.Services.AddTransient<BarcodeScannerViewModel>();
        builder.Services.AddSingleton<WarehouseOperationsViewModel>();
        builder.Services.AddTransient<BaggingViewModel>();
        builder.Services.AddSingleton<ManifestAndDispatchViewModel>();
        builder.Services.AddTransient<DeliveriesViewModel>();
        builder.Services.AddTransient<DeliveryDetailsViewModel>();
        builder.Services.AddSingleton<PodViewModel>();
        builder.Services.AddTransient<FailedDeliveryViewModel>();
        builder.Services.AddTransient<OfflineQueueViewModel>();
        builder.Services.AddTransient<SyncHistoryViewModel>();

        builder.Services.AddTransient<SplashPage>();
        builder.Services.AddTransient<LoginPage>();
        builder.Services.AddTransient<DashboardPage>();
        builder.Services.AddTransient<ProfileSettingsPage>();
        builder.Services.AddTransient<AssignedPickupsPage>();
        builder.Services.AddTransient<PickupDetailsPage>();
        builder.Services.AddTransient<BarcodeScannerPage>();
        builder.Services.AddTransient<ReceivingPage>();
        builder.Services.AddTransient<SortingPage>();
        builder.Services.AddTransient<BaggingPage>();
        builder.Services.AddTransient<ManifestPage>();
        builder.Services.AddTransient<DispatchPage>();
        builder.Services.AddTransient<AssignedDeliveriesPage>();
        builder.Services.AddTransient<DeliveryDetailsPage>();
        builder.Services.AddTransient<OtpVerificationPage>();
        builder.Services.AddTransient<SignatureCapturePage>();
        builder.Services.AddTransient<PhotoCapturePage>();
        builder.Services.AddTransient<FailedDeliveryPage>();
        builder.Services.AddTransient<OfflineQueuePage>();
        builder.Services.AddTransient<SyncHistoryPage>();

        return builder.Build();
    }
}
