using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.Expenses.Infrastructure.Data.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class ClaimLedger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LedgerAttempt",
                table: "erp_expenses_expense_claims",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "LedgerCode",
                table: "erp_expenses_expense_claims",
                type: "NVARCHAR2(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LedgerEntry",
                table: "erp_expenses_expense_claims",
                type: "NVARCHAR2(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LedgerReason",
                table: "erp_expenses_expense_claims",
                type: "NVARCHAR2(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LedgerStatus",
                table: "erp_expenses_expense_claims",
                type: "NVARCHAR2(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "PaidBy",
                table: "erp_expenses_expense_claims",
                type: "NVARCHAR2(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaidFrom",
                table: "erp_expenses_expense_claims",
                type: "NVARCHAR2(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaidOn",
                table: "erp_expenses_expense_claims",
                type: "NVARCHAR2(10)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PaymentAttempt",
                table: "erp_expenses_expense_claims",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "PaymentCode",
                table: "erp_expenses_expense_claims",
                type: "NVARCHAR2(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaymentEntry",
                table: "erp_expenses_expense_claims",
                type: "NVARCHAR2(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaymentReason",
                table: "erp_expenses_expense_claims",
                type: "NVARCHAR2(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaymentReference",
                table: "erp_expenses_expense_claims",
                type: "NVARCHAR2(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaymentStatus",
                table: "erp_expenses_expense_claims",
                type: "NVARCHAR2(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LedgerAttempt",
                table: "erp_expenses_expense_claims");

            migrationBuilder.DropColumn(
                name: "LedgerCode",
                table: "erp_expenses_expense_claims");

            migrationBuilder.DropColumn(
                name: "LedgerEntry",
                table: "erp_expenses_expense_claims");

            migrationBuilder.DropColumn(
                name: "LedgerReason",
                table: "erp_expenses_expense_claims");

            migrationBuilder.DropColumn(
                name: "LedgerStatus",
                table: "erp_expenses_expense_claims");

            migrationBuilder.DropColumn(
                name: "PaidBy",
                table: "erp_expenses_expense_claims");

            migrationBuilder.DropColumn(
                name: "PaidFrom",
                table: "erp_expenses_expense_claims");

            migrationBuilder.DropColumn(
                name: "PaidOn",
                table: "erp_expenses_expense_claims");

            migrationBuilder.DropColumn(
                name: "PaymentAttempt",
                table: "erp_expenses_expense_claims");

            migrationBuilder.DropColumn(
                name: "PaymentCode",
                table: "erp_expenses_expense_claims");

            migrationBuilder.DropColumn(
                name: "PaymentEntry",
                table: "erp_expenses_expense_claims");

            migrationBuilder.DropColumn(
                name: "PaymentReason",
                table: "erp_expenses_expense_claims");

            migrationBuilder.DropColumn(
                name: "PaymentReference",
                table: "erp_expenses_expense_claims");

            migrationBuilder.DropColumn(
                name: "PaymentStatus",
                table: "erp_expenses_expense_claims");
        }
    }
}
