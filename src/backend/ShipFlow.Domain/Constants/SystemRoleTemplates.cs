namespace ShipFlow.Domain.Constants;

public static class SystemRoleTemplates
{
    public const string SuperAdmin = "SuperAdmin";
    public const string CompanyOwner = "Company Owner";
    public const string CompanyAdmin = "Company Administrator";
    public const string BranchManager = "Branch Manager";
    public const string OperationsManager = "Operations Manager";
    public const string BookingStaff = "Booking Staff";
    public const string WarehouseStaff = "Warehouse Staff";
    public const string AccountsStaff = "Accounts Staff";
    public const string CustomerSupportStaff = "Customer Support Staff";
    public const string PickupAgent = "Pickup Agent";
    public const string DeliveryAgent = "Delivery Agent";
    public const string TransportDriver = "Transport Driver";
    public const string Customer = "Customer";

    public static readonly IReadOnlyDictionary<string, string[]> DefaultTenantRoles =
        new Dictionary<string, string[]>
        {
            [CompanyOwner] = SystemPermissions.All.Select(p => p.Code).ToArray(),
            [CompanyAdmin] =
            [
                SystemPermissions.CompanyManage, SystemPermissions.BranchManage, SystemPermissions.UserManage,
                SystemPermissions.RoleManage, SystemPermissions.CustomerManage, SystemPermissions.RateManage,
                SystemPermissions.ShipmentBook, SystemPermissions.ShipmentView, SystemPermissions.ShipmentCancel,
                SystemPermissions.ShipmentHold, SystemPermissions.ReportView, SystemPermissions.AuditView,
                SystemPermissions.SupportManage, SystemPermissions.GlobalManage
            ],
            [BranchManager] =
            [
                SystemPermissions.BranchManage, SystemPermissions.UserManage, SystemPermissions.CustomerManage,
                SystemPermissions.ShipmentBook, SystemPermissions.ShipmentView, SystemPermissions.ShipmentCancel,
                SystemPermissions.ShipmentHold, SystemPermissions.PickupAssign, SystemPermissions.PickupConfirm,
                SystemPermissions.WarehouseReceive, SystemPermissions.WarehouseSort, SystemPermissions.BagManage,
                SystemPermissions.ManifestManage, SystemPermissions.ManifestDispatch, SystemPermissions.DeliveryAssign,
                SystemPermissions.DeliveryComplete, SystemPermissions.DeliveryRto, SystemPermissions.CodReconcile,
                SystemPermissions.ReportView
            ],
            [OperationsManager] =
            [
                SystemPermissions.ShipmentView, SystemPermissions.ShipmentHold, SystemPermissions.PickupAssign,
                SystemPermissions.ManifestManage, SystemPermissions.ManifestDispatch, SystemPermissions.TransitManage,
                SystemPermissions.DeliveryAssign, SystemPermissions.DeliveryRto, SystemPermissions.ReportView
            ],
            [BookingStaff] =
            [
                SystemPermissions.CustomerManage, SystemPermissions.ShipmentBook, SystemPermissions.ShipmentView,
                SystemPermissions.ShipmentCancel, SystemPermissions.PaymentRecord
            ],
            [WarehouseStaff] =
            [
                SystemPermissions.ShipmentView, SystemPermissions.WarehouseReceive, SystemPermissions.WarehouseSort,
                SystemPermissions.BagManage, SystemPermissions.ManifestManage
            ],
            [AccountsStaff] =
            [
                SystemPermissions.CustomerManage, SystemPermissions.ShipmentView, SystemPermissions.BillingInvoice,
                SystemPermissions.PaymentRecord, SystemPermissions.CodReconcile, SystemPermissions.ReportView
            ],
            [CustomerSupportStaff] =
            [
                SystemPermissions.CustomerManage, SystemPermissions.ShipmentView, SystemPermissions.ShipmentHold,
                SystemPermissions.SupportManage
            ],
            [PickupAgent] =
            [
                SystemPermissions.ShipmentView, SystemPermissions.PickupConfirm
            ],
            [DeliveryAgent] =
            [
                SystemPermissions.ShipmentView, SystemPermissions.DeliveryComplete
            ],
            [TransportDriver] =
            [
                SystemPermissions.ShipmentView, SystemPermissions.ManifestDispatch, SystemPermissions.TransitManage
            ],
            [Customer] =
            [
                SystemPermissions.ShipmentBook, SystemPermissions.ShipmentView, SystemPermissions.ShipmentCancel,
                SystemPermissions.SupportManage
            ]
        };
}
