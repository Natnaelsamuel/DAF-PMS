using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DafPms.Modules.Platform.Data.Migrations
{
    /// <inheritdoc />
    public partial class OnboardingSubscriptions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "PlanId",
                schema: "platform",
                table: "Organizations",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "PlanRequired",
                schema: "platform",
                table: "Organizations",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateOnly>(
                name: "RenewalDate",
                schema: "platform",
                table: "Organizations",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Suspended",
                schema: "platform",
                table: "Organizations",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "RegistrationForms",
                schema: "platform",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    Representative = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    Phone = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    Address = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    License = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    Website = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegistrationForms", x => x.Id);
                    table.CheckConstraint("CK_RegistrationForm", "[Id] = 1");
                });

            migrationBuilder.CreateTable(
                name: "Registrations",
                schema: "platform",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubmitterId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VerifiedAtSubmission = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Tin = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    NormalizedTin = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Representative = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    Phone = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    Address = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    License = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Website = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    State = table.Column<int>(type: "int", nullable: false),
                    ReviewerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DecidedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ApprovedOrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Registrations", x => x.Id);
                    table.CheckConstraint("CK_RegistrationDecision", "([State] = 0 AND [ReviewerId] IS NULL AND [DecidedAt] IS NULL AND [ApprovedOrganizationId] IS NULL AND [Reason] IS NULL) OR ([ReviewerId] IS NOT NULL AND [ReviewerId] <> [SubmitterId] AND [DecidedAt] IS NOT NULL AND (([State] = 1 AND [ApprovedOrganizationId] IS NOT NULL AND [Reason] IS NULL) OR ([State] = 2 AND [ApprovedOrganizationId] IS NULL AND [Reason] IS NOT NULL)))");
                    table.ForeignKey(
                        name: "FK_Registrations_Accounts_ReviewerId",
                        column: x => x.ReviewerId,
                        principalSchema: "platform",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Registrations_Accounts_SubmitterId",
                        column: x => x.SubmitterId,
                        principalSchema: "platform",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Registrations_Organizations_ApprovedOrganizationId",
                        column: x => x.ApprovedOrganizationId,
                        principalSchema: "platform",
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SubscriptionPlans",
                schema: "platform",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    NormalizedName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Price = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "varchar(3)", unicode: false, maxLength: 3, nullable: false),
                    TermDays = table.Column<int>(type: "int", nullable: false),
                    MaxUsers = table.Column<int>(type: "int", nullable: false),
                    Available = table.Column<bool>(type: "bit", nullable: false),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubscriptionPlans", x => x.Id);
                    table.CheckConstraint("CK_PlanTerms", "[Price] >= 0 AND [TermDays] BETWEEN 1 AND 3650 AND [MaxUsers] > 0 AND [Currency] = 'ETB'");
                });

            migrationBuilder.CreateIndex(
                name: "IX_Organizations_PlanId",
                schema: "platform",
                table: "Organizations",
                column: "PlanId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_SubscriptionDates",
                schema: "platform",
                table: "Organizations",
                sql: "([PlanId] IS NULL AND [RenewalDate] IS NULL) OR ([PlanId] IS NOT NULL AND [RenewalDate] IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_Registrations_ApprovedOrganizationId",
                schema: "platform",
                table: "Registrations",
                column: "ApprovedOrganizationId",
                unique: true,
                filter: "[ApprovedOrganizationId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Registrations_NormalizedTin",
                schema: "platform",
                table: "Registrations",
                column: "NormalizedTin",
                unique: true,
                filter: "[State] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_Registrations_ReviewerId",
                schema: "platform",
                table: "Registrations",
                column: "ReviewerId");

            migrationBuilder.CreateIndex(
                name: "IX_Registrations_State_VerifiedAtSubmission",
                schema: "platform",
                table: "Registrations",
                columns: new[] { "State", "VerifiedAtSubmission" });

            migrationBuilder.CreateIndex(
                name: "IX_Registrations_SubmitterId_VerifiedAtSubmission",
                schema: "platform",
                table: "Registrations",
                columns: new[] { "SubmitterId", "VerifiedAtSubmission" });

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionPlans_NormalizedName",
                schema: "platform",
                table: "SubscriptionPlans",
                column: "NormalizedName",
                unique: true,
                filter: "[Available] = 1");

            migrationBuilder.AddForeignKey(
                name: "FK_Organizations_SubscriptionPlans_PlanId",
                schema: "platform",
                table: "Organizations",
                column: "PlanId",
                principalSchema: "platform",
                principalTable: "SubscriptionPlans",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Organizations_SubscriptionPlans_PlanId",
                schema: "platform",
                table: "Organizations");

            migrationBuilder.DropTable(
                name: "RegistrationForms",
                schema: "platform");

            migrationBuilder.DropTable(
                name: "Registrations",
                schema: "platform");

            migrationBuilder.DropTable(
                name: "SubscriptionPlans",
                schema: "platform");

            migrationBuilder.DropIndex(
                name: "IX_Organizations_PlanId",
                schema: "platform",
                table: "Organizations");

            migrationBuilder.DropCheckConstraint(
                name: "CK_SubscriptionDates",
                schema: "platform",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "PlanId",
                schema: "platform",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "PlanRequired",
                schema: "platform",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "RenewalDate",
                schema: "platform",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "Suspended",
                schema: "platform",
                table: "Organizations");
        }
    }
}
