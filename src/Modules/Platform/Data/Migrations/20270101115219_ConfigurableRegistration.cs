using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DafPms.Modules.Platform.Data.Migrations
{
    /// <inheritdoc />
    public partial class ConfigurableRegistration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AnswersJson",
                schema: "platform",
                table: "Registrations",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CustomFieldsJson",
                schema: "platform",
                table: "RegistrationForms",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AnswersJson",
                schema: "platform",
                table: "Registrations");

            migrationBuilder.DropColumn(
                name: "CustomFieldsJson",
                schema: "platform",
                table: "RegistrationForms");
        }
    }
}
