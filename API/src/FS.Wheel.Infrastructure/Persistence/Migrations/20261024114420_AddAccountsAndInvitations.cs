using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FS.Wheel.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class AddAccountsAndInvitations : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_Users_Role",
            table: "Users");

        migrationBuilder.DropCheckConstraint(
            name: "CK_ProjectMemberships_Status",
            table: "ProjectMemberships");

        migrationBuilder.AddColumn<bool>(
            name: "MustChangePassword",
            table: "Users",
            type: "bit",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<string>(
            name: "PasswordHash",
            table: "Users",
            type: "varchar(512)",
            unicode: false,
            maxLength: 512,
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "SecurityVersion",
            table: "Users",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<byte[]>(
            name: "RowVersion",
            table: "ProjectMemberships",
            type: "rowversion",
            rowVersion: true,
            nullable: false,
            defaultValue: Array.Empty<byte>());

        migrationBuilder.AddColumn<Guid>(
            name: "CreatorUserId",
            table: "ProductSpaces",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "UX_Users_Administrator",
            table: "Users",
            column: "Role",
            unique: true,
            filter: "[Role] = 1 AND [PasswordHash] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "UX_Users_LoginEmail",
            table: "Users",
            column: "NormalizedEmail",
            unique: true,
            filter: "[PasswordHash] IS NOT NULL");

        migrationBuilder.AddCheckConstraint(
            name: "CK_Users_Role",
            table: "Users",
            sql: "[Role] BETWEEN 0 AND 2");

        migrationBuilder.AddCheckConstraint(
            name: "CK_ProjectMemberships_Status",
            table: "ProjectMemberships",
            sql: "[Status] BETWEEN 0 AND 3");

        migrationBuilder.CreateIndex(
            name: "IX_ProductSpaces_CreatorUserId",
            table: "ProductSpaces",
            column: "CreatorUserId");

        migrationBuilder.AddForeignKey(
            name: "FK_ProductSpaces_Users_CreatorUserId",
            table: "ProductSpaces",
            column: "CreatorUserId",
            principalTable: "Users",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_ProductSpaces_Users_CreatorUserId",
            table: "ProductSpaces");

        migrationBuilder.DropIndex(
            name: "UX_Users_Administrator",
            table: "Users");

        migrationBuilder.DropIndex(
            name: "UX_Users_LoginEmail",
            table: "Users");

        migrationBuilder.DropCheckConstraint(
            name: "CK_Users_Role",
            table: "Users");

        migrationBuilder.DropCheckConstraint(
            name: "CK_ProjectMemberships_Status",
            table: "ProjectMemberships");

        migrationBuilder.DropIndex(
            name: "IX_ProductSpaces_CreatorUserId",
            table: "ProductSpaces");

        migrationBuilder.DropColumn(
            name: "MustChangePassword",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "PasswordHash",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "SecurityVersion",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "RowVersion",
            table: "ProjectMemberships");

        migrationBuilder.DropColumn(
            name: "CreatorUserId",
            table: "ProductSpaces");

        migrationBuilder.AddCheckConstraint(
            name: "CK_Users_Role",
            table: "Users",
            sql: "[Role] BETWEEN 0 AND 1");

        migrationBuilder.AddCheckConstraint(
            name: "CK_ProjectMemberships_Status",
            table: "ProjectMemberships",
            sql: "[Status] BETWEEN 0 AND 2");
    }
}
