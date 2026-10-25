using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Orbit.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class InternetCulture : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "trends",
                columns: table => new
                {
                    id = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    first_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    last_report_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    kind = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: true),
                    summary = table.Column<string>(type: "text", nullable: false),
                    explainer = table.Column<string>(type: "jsonb", nullable: true),
                    keywords = table.Column<List<string>>(type: "text[]", nullable: false),
                    image_url = table.Column<string>(type: "text", nullable: true),
                    image_source_id = table.Column<string>(type: "text", nullable: true),
                    signals = table.Column<string>(type: "jsonb", nullable: false),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    reasons = table.Column<string>(type: "jsonb", nullable: false),
                    score = table.Column<double>(type: "double precision", nullable: false),
                    qualifies = table.Column<bool>(type: "boolean", nullable: false),
                    source_count = table.Column<int>(type: "integer", nullable: false),
                    documented_by_kym = table.Column<bool>(type: "boolean", nullable: false),
                    is_internet_culture = table.Column<bool>(type: "boolean", nullable: false),
                    significance = table.Column<int>(type: "integer", nullable: false),
                    resurfacing = table.Column<bool>(type: "boolean", nullable: false),
                    safety = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    safety_note = table.Column<string>(type: "text", nullable: true),
                    merely_controversial = table.Column<bool>(type: "boolean", nullable: false),
                    synthesis_key = table.Column<string>(type: "text", nullable: true),
                    synthesized_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_trends", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_trends_qualifies_score",
                table: "trends",
                columns: new[] { "qualifies", "score" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "trends");
        }
    }
}
