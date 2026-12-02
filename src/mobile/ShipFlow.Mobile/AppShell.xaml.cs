using ShipFlow.Mobile.Views;

namespace ShipFlow.Mobile;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();

        Routing.RegisterRoute("pickups", typeof(AssignedPickupsPage));
        Routing.RegisterRoute("pickup-details", typeof(PickupDetailsPage));
        Routing.RegisterRoute("scanner", typeof(BarcodeScannerPage));
        Routing.RegisterRoute("receiving", typeof(ReceivingPage));
        Routing.RegisterRoute("sorting", typeof(SortingPage));
        Routing.RegisterRoute("bagging", typeof(BaggingPage));
        Routing.RegisterRoute("manifest", typeof(ManifestPage));
        Routing.RegisterRoute("dispatch", typeof(DispatchPage));
        Routing.RegisterRoute("deliveries", typeof(AssignedDeliveriesPage));
        Routing.RegisterRoute("delivery-details", typeof(DeliveryDetailsPage));
        Routing.RegisterRoute("pod-otp", typeof(OtpVerificationPage));
        Routing.RegisterRoute("pod-signature", typeof(SignatureCapturePage));
        Routing.RegisterRoute("pod-photo", typeof(PhotoCapturePage));
        Routing.RegisterRoute("failed-delivery", typeof(FailedDeliveryPage));
        Routing.RegisterRoute("offline-queue", typeof(OfflineQueuePage));
        Routing.RegisterRoute("sync-history", typeof(SyncHistoryPage));
        Routing.RegisterRoute("profile", typeof(ProfileSettingsPage));
    }
}
