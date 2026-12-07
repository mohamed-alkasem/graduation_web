using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Graduation_Project.Migrations
{
    /// <inheritdoc />
    public partial class PostingTagCacheAndUnmeasurableFlags : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ExtractedDomainTags",
                table: "Opportunities",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExtractedSkillTags",
                table: "Opportunities",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TagSourceHash",
                table: "Opportunities",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "TagsExtractedAt",
                table: "Opportunities",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UnmeasurableComponents",
                table: "Applications",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ExtractedDomainTags",
                table: "Opportunities");

            migrationBuilder.DropColumn(
                name: "ExtractedSkillTags",
                table: "Opportunities");

            migrationBuilder.DropColumn(
                name: "TagSourceHash",
                table: "Opportunities");

            migrationBuilder.DropColumn(
                name: "TagsExtractedAt",
                table: "Opportunities");

            migrationBuilder.DropColumn(
                name: "UnmeasurableComponents",
                table: "Applications");
        }
    }
}
