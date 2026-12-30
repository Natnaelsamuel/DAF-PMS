using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DafPms.Modules.Platform.Data.CompanyMigrations
{
    /// <inheritdoc />
    public partial class CompanyRoles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "platform");

            migrationBuilder.CreateTable(
                name: "CompanyRoles",
                schema: "platform",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    NormalizedName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Permissions = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompanyRoles", x => new { x.OrganizationId, x.Id });
                });

            migrationBuilder.CreateTable(
                name: "CompanyRoleAssignments",
                schema: "platform",
                columns: table => new
                {
                    RoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompanyRoleAssignments", x => new { x.OrganizationId, x.RoleId, x.MemberId });
                    // The account directory belongs to the other context in this module.
                    table.ForeignKey(
                        name: "FK_CompanyRoleAssignments_Grants_OrganizationId_MemberId",
                        columns: x => new { x.OrganizationId, x.MemberId },
                        principalSchema: "platform",
                        principalTable: "Grants",
                        principalColumns: new[] { "OrganizationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompanyRoleAssignments_CompanyRoles_OrganizationId_RoleId",
                        columns: x => new { x.OrganizationId, x.RoleId },
                        principalSchema: "platform",
                        principalTable: "CompanyRoles",
                        principalColumns: new[] { "OrganizationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CompanyRoleAssignments_OrganizationId_MemberId",
                schema: "platform",
                table: "CompanyRoleAssignments",
                columns: new[] { "OrganizationId", "MemberId" });

            migrationBuilder.CreateIndex(
                name: "IX_CompanyRoles_OrganizationId_NormalizedName",
                schema: "platform",
                table: "CompanyRoles",
                columns: new[] { "OrganizationId", "NormalizedName" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CompanyRoleAssignments",
                schema: "platform");

            migrationBuilder.DropTable(
                name: "CompanyRoles",
                schema: "platform");
        }
    }
}
