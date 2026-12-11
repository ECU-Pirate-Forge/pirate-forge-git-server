using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PirateForgeGitServer.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LinkRubricsToAssignments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "RubricId",
                table: "Assignments",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Assignments_RubricId",
                table: "Assignments",
                column: "RubricId");

            migrationBuilder.AddForeignKey(
                name: "FK_Assignments_Rubrics_RubricId",
                table: "Assignments",
                column: "RubricId",
                principalTable: "Rubrics",
                principalColumn: "RubricId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Assignments_Rubrics_RubricId",
                table: "Assignments");

            migrationBuilder.DropIndex(
                name: "IX_Assignments_RubricId",
                table: "Assignments");

            migrationBuilder.DropColumn(
                name: "RubricId",
                table: "Assignments");
        }
    }
}
