using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EventManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddEventRegistrationWindow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "RegistrationEndAtUtc",
                table: "Events",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RegistrationStartAtUtc",
                table: "Events",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Events_RegistrationWindow",
                table: "Events",
                sql: "([RegistrationStartAtUtc] IS NULL AND [RegistrationEndAtUtc] IS NULL) OR ([RegistrationStartAtUtc] IS NOT NULL AND [RegistrationEndAtUtc] IS NOT NULL AND [RegistrationEndAtUtc] > [RegistrationStartAtUtc] AND [RegistrationEndAtUtc] <= [StartAtUtc])");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Events_RegistrationWindow",
                table: "Events");

            migrationBuilder.DropColumn(
                name: "RegistrationEndAtUtc",
                table: "Events");

            migrationBuilder.DropColumn(
                name: "RegistrationStartAtUtc",
                table: "Events");
        }
    }
}
