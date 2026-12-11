namespace ShipFlow.Domain.Constants;

public static class SystemPermissions
{
    public const string CompanyManage = "company.manage";
    public const string BranchManage = "branch.manage";
    public const string UserManage = "user.manage";
    public const string RoleManage = "role.manage";
    public const string CustomerManage = "customer.manage";
    public const string RateManage = "rate.manage";
    public const string ShipmentBook = "shipment.book";
    public const string ShipmentView = "shipment.view";
    public const string ShipmentCancel = "shipment.cancel";
    public const string ShipmentHold = "shipment.hold";
    public const string PickupAssign = "pickup.assign";
    public const string PickupConfirm = "pickup.confirm";
    public const string WarehouseReceive = "warehouse.receive";
    public const string WarehouseSort = "warehouse.sort";
    public const string BagManage = "bag.manage";
    public const string ManifestManage = "manifest.manage";
    public const string ManifestDispatch = "manifest.dispatch";
    public const string TransitManage = "transit.manage";
    public const string DeliveryAssign = "delivery.assign";
    public const string DeliveryComplete = "delivery.complete";
    public const string DeliveryRto = "delivery.rto";
    public const string BillingInvoice = "billing.invoice";
    public const string PaymentRecord = "payment.record";
    public const string CodReconcile = "cod.reconcile";
    public const string ReportView = "report.view";
    public const string AuditView = "audit.view";
    public const string SupportManage = "support.manage";
    public const string GlobalManage = "global.manage";

    public static readonly IReadOnlyList<(string Code, string Module, string Description)> All =
    [
        (CompanyManage, "Organization", "Manage company profile, settings, and subscription"),
        (BranchManage, "Organization", "Create and manage branches and warehouses"),
        (UserManage, "Security", "Create and manage tenant staff users and branch assignments"),
        (RoleManage, "Security", "Create and customize roles and permissions"),
        (CustomerManage, "Customers", "Manage customers, credit limits, and address books"),
        (RateManage, "Rating", "Manage service types, rate cards, and weight slabs"),
        (ShipmentBook, "Shipments", "Create shipment bookings and generate AWBs"),
        (ShipmentView, "Shipments", "View shipment details and timelines"),
        (ShipmentCancel, "Shipments", "Cancel eligible shipments"),
        (ShipmentHold, "Shipments", "Place or release shipment holds"),
        (PickupAssign, "Pickup", "Assign pickup agents to pickup requests"),
        (PickupConfirm, "Pickup", "Confirm or fail assigned pickups"),
        (WarehouseReceive, "Warehouse", "Perform origin and destination receiving scans"),
        (WarehouseSort, "Warehouse", "Sort received shipments"),
        (BagManage, "Bagging", "Create, load, seal, and reopen bags"),
        (ManifestManage, "Dispatch", "Create, close, and receive linehaul manifests"),
        (ManifestDispatch, "Dispatch", "Dispatch closed manifests"),
        (TransitManage, "Transit", "Record linehaul transit checkpoints and exceptions"),
        (DeliveryAssign, "Delivery", "Assign delivery agents and schedule reattempts"),
        (DeliveryComplete, "Delivery", "Complete delivery with POD or log failure"),
        (DeliveryRto, "Delivery", "Approve and manage Return to Origin (RTO)"),
        (BillingInvoice, "Billing", "Generate and void customer invoices"),
        (PaymentRecord, "Billing", "Record invoice payments"),
        (CodReconcile, "Billing", "Reconcile COD collections and shipper remittances"),
        (ReportView, "Reporting", "View operational and financial analytics reports"),
        (AuditView, "Security", "View immutable tenant audit logs"),
        (SupportManage, "Support", "Manage customer and tenant support tickets"),
        (GlobalManage, "Global", "Manage multi-currency FX rates, white-label branding, webhooks, and API keys")
    ];
}
