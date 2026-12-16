using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ReservArte.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddWhatsAppSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ExternalTemplateName",
                table: "MessageTemplates",
                type: "character varying(512)",
                maxLength: 512,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExternalTemplateVariables",
                table: "MessageTemplates",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "OrganizationWhatsAppSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Provider = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "none"),
                    WahaSession = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    MetaPhoneNumberId = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    MetaAccessTokenProtected = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    WahaRiskAcceptedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    WahaRiskAcceptedByUserId = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrganizationWhatsAppSettings", x => x.Id);
                    table.CheckConstraint("CK_OrganizationWhatsAppSettings_Provider", "\"Provider\" IN ('none', 'waha', 'meta')");
                    table.ForeignKey(
                        name: "FK_OrganizationWhatsAppSettings_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationWhatsAppSettings_OrganizationId",
                table: "OrganizationWhatsAppSettings",
                column: "OrganizationId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OrganizationWhatsAppSettings");

            migrationBuilder.DropColumn(
                name: "ExternalTemplateName",
                table: "MessageTemplates");

            migrationBuilder.DropColumn(
                name: "ExternalTemplateVariables",
                table: "MessageTemplates");
        }
    }
}
