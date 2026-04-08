using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dockwise.API.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "analysis_records",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    session_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    dockerfile_raw = table.Column<string>(type: "text", nullable: false),
                    overall_score = table.Column<int>(type: "integer", nullable: false),
                    score_security = table.Column<int>(type: "integer", nullable: false),
                    score_perf = table.Column<int>(type: "integer", nullable: false),
                    score_size = table.Column<int>(type: "integer", nullable: false),
                    score_maint = table.Column<int>(type: "integer", nullable: false),
                    violation_count = table.Column<int>(type: "integer", nullable: false),
                    grade = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    report_json = table.Column<string>(type: "jsonb", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_analysis_records", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_analysis_records_created_at",
                table: "analysis_records",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "ix_analysis_records_session_id",
                table: "analysis_records",
                column: "session_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "analysis_records");
        }
    }
}
