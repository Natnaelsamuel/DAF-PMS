using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DafPms.Modules.Platform.Data.Migrations
{
    /// <inheritdoc />
    public partial class StaffRoles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsPlatformStaff",
                schema: "platform",
                table: "Accounts",
                type: "bit",
                nullable: false,
                defaultValue: false);

            // Existing bootstrap accounts gain new staff permissions. Require a fresh sign-in.
            migrationBuilder.Sql("""
                UPDATE [platform].[Accounts]
                SET [IsPlatformStaff] = 1, [SecurityStamp] = CONVERT(nvarchar(36), NEWID())
                WHERE [IsBootstrapAdministrator] = 1
                """);

            migrationBuilder.CreateTable(
                name: "StaffRoles",
                schema: "platform",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    NormalizedName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Permissions = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StaffRoles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "StaffRoleAssignments",
                schema: "platform",
                columns: table => new
                {
                    RoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StaffRoleAssignments", x => new { x.RoleId, x.MemberId });
                    table.ForeignKey(
                        name: "FK_StaffRoleAssignments_Accounts_MemberId",
                        column: x => x.MemberId,
                        principalSchema: "platform",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StaffRoleAssignments_StaffRoles_RoleId",
                        column: x => x.RoleId,
                        principalSchema: "platform",
                        principalTable: "StaffRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Grants_OrganizationId_Id",
                schema: "platform",
                table: "Grants",
                columns: new[] { "OrganizationId", "Id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StaffRoleAssignments_MemberId",
                schema: "platform",
                table: "StaffRoleAssignments",
                column: "MemberId");

            migrationBuilder.CreateIndex(
                name: "IX_StaffRoles_NormalizedName",
                schema: "platform",
                table: "StaffRoles",
                column: "NormalizedName",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StaffRoleAssignments",
                schema: "platform");

            migrationBuilder.DropTable(
                name: "StaffRoles",
                schema: "platform");

            migrationBuilder.DropIndex(
                name: "IX_Grants_OrganizationId_Id",
                schema: "platform",
                table: "Grants");

            migrationBuilder.DropColumn(
                name: "IsPlatformStaff",
                schema: "platform",
                table: "Accounts");
        }
    }
}
