using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.Expenses.Infrastructure.Data.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class CategoriesAndClaims : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "erp_expenses_expense_categories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Code = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    NameEn = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    ReceiptRequired = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    VatReclaimable = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    IsActive = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    Version = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_expenses_expense_categories", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_expenses_expense_claims",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    EmployeeNumber = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Currency = table.Column<string>(type: "NVARCHAR2(3)", maxLength: 3, nullable: false),
                    Purpose = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    Status = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    CreatedBy = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: true),
                    SubmittedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    SubmittedBy = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: true),
                    DecidedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    DecidedBy = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: true),
                    RejectedReason = table.Column<string>(type: "NVARCHAR2(500)", maxLength: 500, nullable: true),
                    Version = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_expenses_expense_claims", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "expense_claim_lines",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    Number = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    Date = table.Column<string>(type: "NVARCHAR2(10)", nullable: false),
                    CategoryCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Description = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: true),
                    Amount = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    VatAmount = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    ReceiptRef = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: true),
                    ClaimId = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_expense_claim_lines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_expense_claim_lines_erp_expenses_expense_claims_ClaimId",
                        column: x => x.ClaimId,
                        principalTable: "erp_expenses_expense_claims",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_erp_expenses_expense_categories_TenantId",
                table: "erp_expenses_expense_categories",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_expenses_expense_categories_TenantId_CompanyCode_Code",
                table: "erp_expenses_expense_categories",
                columns: new[] { "TenantId", "CompanyCode", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_expenses_expense_claims_TenantId",
                table: "erp_expenses_expense_claims",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_expenses_expense_claims_TenantId_CompanyCode_EmployeeNumber",
                table: "erp_expenses_expense_claims",
                columns: new[] { "TenantId", "CompanyCode", "EmployeeNumber" });

            migrationBuilder.CreateIndex(
                name: "IX_erp_expenses_expense_claims_TenantId_CompanyCode_Status",
                table: "erp_expenses_expense_claims",
                columns: new[] { "TenantId", "CompanyCode", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_expense_claim_lines_ClaimId_Number",
                table: "expense_claim_lines",
                columns: new[] { "ClaimId", "Number" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "erp_expenses_expense_categories");

            migrationBuilder.DropTable(
                name: "expense_claim_lines");

            migrationBuilder.DropTable(
                name: "erp_expenses_expense_claims");
        }
    }
}
