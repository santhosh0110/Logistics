using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShipFlow.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPickupWarehouseAndBagging : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Bags",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BagCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    OriginBranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DestinationBranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    SealNumber = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    SealedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    SealedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReopenReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Bags", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Bags_Branches_DestinationBranchId",
                        column: x => x.DestinationBranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Bags_Branches_OriginBranchId",
                        column: x => x.OriginBranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Bags_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PickupRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ShipmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OriginBranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ScheduledWindowStartUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    ScheduledWindowEndUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    AssignedAgentUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FailureReasonCode = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    Remarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CollectedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PickupRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PickupRequests_Branches_OriginBranchId",
                        column: x => x.OriginBranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PickupRequests_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PickupRequests_Shipments_ShipmentId",
                        column: x => x.ShipmentId,
                        principalTable: "Shipments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "WarehouseScans",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ShipmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ScanStage = table.Column<int>(type: "int", nullable: false),
                    Condition = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    IsDuplicate = table.Column<bool>(type: "bit", nullable: false),
                    DiscrepancyNotes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SortingCategory = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    ScannedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ScannedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WarehouseScans", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WarehouseScans_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WarehouseScans_Shipments_ShipmentId",
                        column: x => x.ShipmentId,
                        principalTable: "Shipments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "BagShipments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BagId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ShipmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AddedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AddedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BagShipments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BagShipments_Bags_BagId",
                        column: x => x.BagId,
                        principalTable: "Bags",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_BagShipments_Shipments_ShipmentId",
                        column: x => x.ShipmentId,
                        principalTable: "Shipments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PickupAssignments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PickupRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AgentUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssignedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssignedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CompletedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    FailureReasonCode = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    Remarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PickupAssignments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PickupAssignments_PickupRequests_PickupRequestId",
                        column: x => x.PickupRequestId,
                        principalTable: "PickupRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Bags_DestinationBranchId",
                table: "Bags",
                column: "DestinationBranchId");

            migrationBuilder.CreateIndex(
                name: "IX_Bags_OriginBranchId",
                table: "Bags",
                column: "OriginBranchId");

            migrationBuilder.CreateIndex(
                name: "UX_Bags_Company_BagCode",
                table: "Bags",
                columns: new[] { "CompanyId", "BagCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BagShipments_BagId",
                table: "BagShipments",
                column: "BagId");

            migrationBuilder.CreateIndex(
                name: "IX_BagShipments_CompanyId_BagId_ShipmentId",
                table: "BagShipments",
                columns: new[] { "CompanyId", "BagId", "ShipmentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BagShipments_ShipmentId",
                table: "BagShipments",
                column: "ShipmentId");

            migrationBuilder.CreateIndex(
                name: "IX_PickupAssignments_CompanyId_AgentUserId_IsActive",
                table: "PickupAssignments",
                columns: new[] { "CompanyId", "AgentUserId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_PickupAssignments_PickupRequestId",
                table: "PickupAssignments",
                column: "PickupRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_PickupRequests_CompanyId_AssignedAgentUserId_Status",
                table: "PickupRequests",
                columns: new[] { "CompanyId", "AssignedAgentUserId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_PickupRequests_CompanyId_OriginBranchId_Status",
                table: "PickupRequests",
                columns: new[] { "CompanyId", "OriginBranchId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_PickupRequests_CompanyId_ShipmentId",
                table: "PickupRequests",
                columns: new[] { "CompanyId", "ShipmentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PickupRequests_OriginBranchId",
                table: "PickupRequests",
                column: "OriginBranchId");

            migrationBuilder.CreateIndex(
                name: "IX_PickupRequests_ShipmentId",
                table: "PickupRequests",
                column: "ShipmentId");

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseScans_BranchId",
                table: "WarehouseScans",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseScans_CompanyId_ShipmentId_ScannedAtUtc",
                table: "WarehouseScans",
                columns: new[] { "CompanyId", "ShipmentId", "ScannedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_WarehouseScans_ShipmentId",
                table: "WarehouseScans",
                column: "ShipmentId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BagShipments");

            migrationBuilder.DropTable(
                name: "PickupAssignments");

            migrationBuilder.DropTable(
                name: "WarehouseScans");

            migrationBuilder.DropTable(
                name: "Bags");

            migrationBuilder.DropTable(
                name: "PickupRequests");
        }
    }
}
