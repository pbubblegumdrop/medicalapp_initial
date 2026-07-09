using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MedicalApp.Migrations
{
    /// <inheritdoc />
    public partial class AddConsentColumnsToReferral : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PatientConsents_ReferralReport_ReferralReportId",
                table: "PatientConsents");

            migrationBuilder.DropTable(
                name: "ReferralReport");

            migrationBuilder.DropIndex(
                name: "IX_PatientConsents_ReferralReportId",
                table: "PatientConsents");

            migrationBuilder.DropColumn(
                name: "ReferralReportId",
                table: "PatientConsents");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ReferralReportId",
                table: "PatientConsents",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "ReferralReport",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FromDoctorId = table.Column<int>(type: "int", nullable: false),
                    PatientId = table.Column<int>(type: "int", nullable: false),
                    ToDoctorId = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    FileUrl = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ResponseAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Summary = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReferralReport", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReferralReport_Doctors_FromDoctorId",
                        column: x => x.FromDoctorId,
                        principalTable: "Doctors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ReferralReport_Doctors_ToDoctorId",
                        column: x => x.ToDoctorId,
                        principalTable: "Doctors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ReferralReport_Patients_PatientId",
                        column: x => x.PatientId,
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PatientConsents_ReferralReportId",
                table: "PatientConsents",
                column: "ReferralReportId");

            migrationBuilder.CreateIndex(
                name: "IX_ReferralReport_FromDoctorId",
                table: "ReferralReport",
                column: "FromDoctorId");

            migrationBuilder.CreateIndex(
                name: "IX_ReferralReport_PatientId",
                table: "ReferralReport",
                column: "PatientId");

            migrationBuilder.CreateIndex(
                name: "IX_ReferralReport_ToDoctorId",
                table: "ReferralReport",
                column: "ToDoctorId");

            migrationBuilder.AddForeignKey(
                name: "FK_PatientConsents_ReferralReport_ReferralReportId",
                table: "PatientConsents",
                column: "ReferralReportId",
                principalTable: "ReferralReport",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
