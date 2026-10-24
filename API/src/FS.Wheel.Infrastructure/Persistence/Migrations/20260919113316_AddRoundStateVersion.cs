using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FS.Wheel.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class AddRoundStateVersion : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<long>(
            name: "StateVersion",
            table: "ReleaseRounds",
            type: "bigint",
            nullable: false,
            defaultValue: 1L);

        migrationBuilder.AddCheckConstraint(
            name: "CK_ReleaseRounds_StateVersion",
            table: "ReleaseRounds",
            sql: "[StateVersion] > 0");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_ReleaseRounds_StateVersion",
            table: "ReleaseRounds");

        migrationBuilder.DropColumn(
            name: "StateVersion",
            table: "ReleaseRounds");
    }
}
