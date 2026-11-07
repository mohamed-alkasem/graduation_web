using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Graduation_Project.Migrations
{
    /// <inheritdoc />
    public partial class CascadeStudentDeletionAndDropRawAiResponse : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Applications_StudentProfiles_StudentProfileId",
                table: "Applications");

            migrationBuilder.DropColumn(
                name: "RawAiResponse",
                table: "ProjectEvaluations");

            migrationBuilder.AddForeignKey(
                name: "FK_Applications_StudentProfiles_StudentProfileId",
                table: "Applications",
                column: "StudentProfileId",
                principalTable: "StudentProfiles",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Applications_StudentProfiles_StudentProfileId",
                table: "Applications");

            migrationBuilder.AddColumn<string>(
                name: "RawAiResponse",
                table: "ProjectEvaluations",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Applications_StudentProfiles_StudentProfileId",
                table: "Applications",
                column: "StudentProfileId",
                principalTable: "StudentProfiles",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
