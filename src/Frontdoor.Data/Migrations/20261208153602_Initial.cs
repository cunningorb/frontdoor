using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Frontdoor.Data.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "submissions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    submitter_id = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    owning_team = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    current_commit = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    approved_commit = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    approved_by = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                    pending_sign_off = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_submissions", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_submissions_owning_team_status",
                table: "submissions",
                columns: new[] { "owning_team", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_submissions_submitter_id",
                table: "submissions",
                column: "submitter_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "submissions");
        }
    }
}
