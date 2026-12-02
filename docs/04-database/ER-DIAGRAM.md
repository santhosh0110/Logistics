# Entity Relationship Diagram — ShipFlow

**Document ID**: `DOC-DB-002`  
**Phase**: Phase 4 — Database Design  

---

```mermaid
erDiagram
    SubscriptionPlans ||--o{ CompanySubscriptions : "defines"
    Companies ||--o{ CompanySubscriptions : "subscribes"
    Companies ||--|| CompanySettings : "configures"
    Companies ||--o{ Branches : "owns"
    Branches ||--o{ Warehouses : "contains"
    Companies ||--o{ Users : "employs/registers"
    Users }o--o{ Roles : "via UserRoles"
    Roles }o--o{ Permissions : "via RolePermissions"
    Users }o--o{ Branches : "via UserBranches"

    Companies ||--o{ Customers : "serves"
    Customers ||--o{ CustomerAddresses : "saves"
    Companies ||--o{ ServiceTypes : "offers"
    Companies ||--o{ RateCards : "prices"
    RateCards ||--o{ RateSlabs : "tiers"

    Customers ||--o{ Shipments : "books"
    Branches ||--o{ Shipments : "origin/destination"
    Shipments ||--o{ ShipmentPackages : "contains"
    Shipments ||--o{ ShipmentTrackings : "logs"
    Shipments ||--o{ ShipmentDocuments : "attaches"

    Shipments ||--o{ PickupRequests : "schedules"
    PickupRequests ||--o{ PickupAssignments : "assigns"

    Branches ||--o{ Bags : "origin/dest"
    Bags ||--o{ BagShipments : "groups"
    Shipments ||--o{ BagShipments : "packed_in"
    Shipments ||--o{ WarehouseScans : "scanned"

    Vehicles ||--o{ Manifests : "hauls"
    Drivers ||--o{ Manifests : "drives"
    Manifests ||--o{ ManifestItems : "carries_bags_or_shipments"
    Manifests ||--o{ TransitEvents : "records"

    Shipments ||--o{ DeliveryAssignments : "assigns"
    Shipments ||--o{ DeliveryAttempts : "attempts"
    Shipments ||--o| ProofOfDeliveries : "evidences"

    Customers ||--o{ Invoices : "billed"
    Invoices ||--o{ InvoiceItems : "details"
    Invoices ||--o{ Payments : "settles"
    Shipments ||--o{ CODTransactions : "collects"
```
