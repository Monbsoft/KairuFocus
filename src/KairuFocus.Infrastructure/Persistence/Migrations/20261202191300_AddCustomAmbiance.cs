using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KairuFocus.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCustomAmbiance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CustomAmbianceKind",
                table: "MemberProfiles",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CustomAmbianceLabel",
                table: "MemberProfiles",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CustomAmbianceYouTubeId",
                table: "MemberProfiles",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CustomAmbianceKind",
                table: "MemberProfiles");

            migrationBuilder.DropColumn(
                name: "CustomAmbianceLabel",
                table: "MemberProfiles");

            migrationBuilder.DropColumn(
                name: "CustomAmbianceYouTubeId",
                table: "MemberProfiles");
        }
    }
}
