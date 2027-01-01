using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DafPms.Modules.Platform.Data.Migrations
{
    /// <inheritdoc />
    public partial class MembershipIntegrity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "Version",
                schema: "platform",
                table: "Grants",
                type: "rowversion",
                rowVersion: true,
                nullable: false);

            migrationBuilder.AddForeignKey(
                name: "FK_Grants_Organizations_OrganizationId",
                schema: "platform",
                table: "Grants",
                column: "OrganizationId",
                principalSchema: "platform",
                principalTable: "Organizations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Grants_Organizations_OrganizationId",
                schema: "platform",
                table: "Grants");

            migrationBuilder.DropColumn(
                name: "Version",
                schema: "platform",
                table: "Grants");
        }
    }
}
