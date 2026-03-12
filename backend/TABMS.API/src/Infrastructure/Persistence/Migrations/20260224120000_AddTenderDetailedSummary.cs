using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TABMS.API.src.Infrastructure.Persistence.Migrations
{
    public partial class AddTenderDetailedSummary : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DetailedSummary",
                table: "TenderAnalyses",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SummaryGeneratedAt",
                table: "TenderAnalyses",
                type: "datetime2",
                nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DetailedSummary",
                table: "TenderAnalyses");

            migrationBuilder.DropColumn(
                name: "SummaryGeneratedAt",
                table: "TenderAnalyses");
        }
    }
}