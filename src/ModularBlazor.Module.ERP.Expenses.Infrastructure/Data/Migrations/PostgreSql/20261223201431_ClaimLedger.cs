using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.Expenses.Infrastructure.Data.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class ClaimLedger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LedgerAttempt",
                schema: "erp_expenses",
                table: "expense_claims",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "LedgerCode",
                schema: "erp_expenses",
                table: "expense_claims",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LedgerEntry",
                schema: "erp_expenses",
                table: "expense_claims",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LedgerReason",
                schema: "erp_expenses",
                table: "expense_claims",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LedgerStatus",
                schema: "erp_expenses",
                table: "expense_claims",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "PaidBy",
                schema: "erp_expenses",
                table: "expense_claims",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaidFrom",
                schema: "erp_expenses",
                table: "expense_claims",
                type: "character varying(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "PaidOn",
                schema: "erp_expenses",
                table: "expense_claims",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PaymentAttempt",
                schema: "erp_expenses",
                table: "expense_claims",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "PaymentCode",
                schema: "erp_expenses",
                table: "expense_claims",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaymentEntry",
                schema: "erp_expenses",
                table: "expense_claims",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaymentReason",
                schema: "erp_expenses",
                table: "expense_claims",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaymentReference",
                schema: "erp_expenses",
                table: "expense_claims",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaymentStatus",
                schema: "erp_expenses",
                table: "expense_claims",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LedgerAttempt",
                schema: "erp_expenses",
                table: "expense_claims");

            migrationBuilder.DropColumn(
                name: "LedgerCode",
                schema: "erp_expenses",
                table: "expense_claims");

            migrationBuilder.DropColumn(
                name: "LedgerEntry",
                schema: "erp_expenses",
                table: "expense_claims");

            migrationBuilder.DropColumn(
                name: "LedgerReason",
                schema: "erp_expenses",
                table: "expense_claims");

            migrationBuilder.DropColumn(
                name: "LedgerStatus",
                schema: "erp_expenses",
                table: "expense_claims");

            migrationBuilder.DropColumn(
                name: "PaidBy",
                schema: "erp_expenses",
                table: "expense_claims");

            migrationBuilder.DropColumn(
                name: "PaidFrom",
                schema: "erp_expenses",
                table: "expense_claims");

            migrationBuilder.DropColumn(
                name: "PaidOn",
                schema: "erp_expenses",
                table: "expense_claims");

            migrationBuilder.DropColumn(
                name: "PaymentAttempt",
                schema: "erp_expenses",
                table: "expense_claims");

            migrationBuilder.DropColumn(
                name: "PaymentCode",
                schema: "erp_expenses",
                table: "expense_claims");

            migrationBuilder.DropColumn(
                name: "PaymentEntry",
                schema: "erp_expenses",
                table: "expense_claims");

            migrationBuilder.DropColumn(
                name: "PaymentReason",
                schema: "erp_expenses",
                table: "expense_claims");

            migrationBuilder.DropColumn(
                name: "PaymentReference",
                schema: "erp_expenses",
                table: "expense_claims");

            migrationBuilder.DropColumn(
                name: "PaymentStatus",
                schema: "erp_expenses",
                table: "expense_claims");
        }
    }
}
