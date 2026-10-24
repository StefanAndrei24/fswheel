using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
#pragma warning disable CA1861 // EF migration code is generated with inline column arrays.

namespace FS.Wheel.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class InitialDomainSchema : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ProductSpaces",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                Slug = table.Column<string>(type: "varchar(80)", unicode: false, maxLength: 80, nullable: false),
                IsArchived = table.Column<bool>(type: "bit", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProductSpaces", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Users",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                EntraObjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Email = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: false),
                NormalizedEmail = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: false),
                DisplayName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Role = table.Column<int>(type: "int", nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Users", x => x.Id);
                table.CheckConstraint("CK_Users_Role", "[Role] BETWEEN 0 AND 1");
            });

        migrationBuilder.CreateTable(
            name: "IdempotencyRecords",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ActorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Operation = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: false),
                Key = table.Column<string>(type: "varchar(200)", unicode: false, maxLength: 200, nullable: false),
                RequestHash = table.Column<string>(type: "varchar(128)", unicode: false, maxLength: 128, nullable: false),
                Status = table.Column<int>(type: "int", nullable: false),
                ResponseStatusCode = table.Column<int>(type: "int", nullable: true),
                ResponseBody = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false),
                CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_IdempotencyRecords", x => x.Id);
                table.CheckConstraint("CK_IdempotencyRecords_Status", "[Status] BETWEEN 0 AND 2");
                table.ForeignKey(
                    name: "FK_IdempotencyRecords_Users_ActorUserId",
                    column: x => x.ActorUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ProjectMemberships",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ProductSpaceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                InvitedEmail = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: true),
                NormalizedInvitedEmail = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: true),
                Role = table.Column<int>(type: "int", nullable: false),
                Status = table.Column<int>(type: "int", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProjectMemberships", x => x.Id);
                table.CheckConstraint("CK_ProjectMemberships_ActiveHasUser", "[Status] <> 1 OR [UserId] IS NOT NULL");
                table.CheckConstraint("CK_ProjectMemberships_PendingHasEmail", "[Status] <> 0 OR [NormalizedInvitedEmail] IS NOT NULL");
                table.CheckConstraint("CK_ProjectMemberships_Role", "[Role] BETWEEN 0 AND 1");
                table.CheckConstraint("CK_ProjectMemberships_Status", "[Status] BETWEEN 0 AND 2");
                table.ForeignKey(
                    name: "FK_ProjectMemberships_ProductSpaces_ProductSpaceId",
                    column: x => x.ProductSpaceId,
                    principalTable: "ProductSpaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ProjectMemberships_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "AuditEvents",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ActorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                ProductSpaceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                RoundId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Action = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: false),
                MetadataJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                OccurredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AuditEvents", x => x.Id);
                table.CheckConstraint("CK_AuditEvents_MetadataJson", "[MetadataJson] IS NULL OR ISJSON([MetadataJson]) = 1");
                table.ForeignKey(
                    name: "FK_AuditEvents_ProductSpaces_ProductSpaceId",
                    column: x => x.ProductSpaceId,
                    principalTable: "ProductSpaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_AuditEvents_Users_ActorUserId",
                    column: x => x.ActorUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "DrawAudits",
            columns: table => new
            {
                RoundId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CandidateCount = table.Column<int>(type: "int", nullable: false),
                AlgorithmVersion = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                CandidateSetHash = table.Column<string>(type: "varchar(128)", unicode: false, maxLength: 128, nullable: false),
                SelectionIndex = table.Column<int>(type: "int", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DrawAudits", x => x.RoundId);
                table.CheckConstraint("CK_DrawAudits_CandidateCount", "[CandidateCount] >= 2");
                table.CheckConstraint("CK_DrawAudits_SelectionIndex", "[SelectionIndex] >= 0 AND [SelectionIndex] < [CandidateCount]");
            });

        migrationBuilder.CreateTable(
            name: "ReleaseRounds",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ProductSpaceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Sequence = table.Column<int>(type: "int", nullable: false),
                RequiredLetter = table.Column<string>(type: "char(1)", unicode: false, nullable: false),
                Prompt = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                SpinDurationMs = table.Column<int>(type: "int", nullable: false),
                DeadlineAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true),
                OpenedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true),
                LockedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true),
                StartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true),
                SpinEndsAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true),
                CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true),
                CancelledAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true),
                SelectedSubmissionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ReleaseRounds", x => x.Id);
                table.CheckConstraint("CK_ReleaseRounds_RequiredLetter", "LEN([RequiredLetter]) = 1 AND [RequiredLetter] COLLATE Latin1_General_100_BIN2 >= 'A' AND [RequiredLetter] COLLATE Latin1_General_100_BIN2 <= 'Z'");
                table.CheckConstraint("CK_ReleaseRounds_Sequence", "[Sequence] > 0");
                table.CheckConstraint("CK_ReleaseRounds_SpinDurationMs", "[SpinDurationMs] BETWEEN 1000 AND 15000");
                table.CheckConstraint("CK_ReleaseRounds_Status", "[Status] BETWEEN 0 AND 5");
                table.ForeignKey(
                    name: "FK_ReleaseRounds_ProductSpaces_ProductSpaceId",
                    column: x => x.ProductSpaceId,
                    principalTable: "ProductSpaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Submissions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                RoundId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ProposedName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                NormalizedName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false),
                DeletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Submissions", x => x.Id);
                table.ForeignKey(
                    name: "FK_Submissions_ReleaseRounds_RoundId",
                    column: x => x.RoundId,
                    principalTable: "ReleaseRounds",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Submissions_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AuditEvents_ActorUserId",
            table: "AuditEvents",
            column: "ActorUserId");

        migrationBuilder.CreateIndex(
            name: "IX_AuditEvents_ProductSpaceId_OccurredAtUtc",
            table: "AuditEvents",
            columns: new[] { "ProductSpaceId", "OccurredAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_AuditEvents_RoundId",
            table: "AuditEvents",
            column: "RoundId");

        migrationBuilder.CreateIndex(
            name: "UX_IdempotencyRecords_Actor_Operation_Key",
            table: "IdempotencyRecords",
            columns: new[] { "ActorUserId", "Operation", "Key" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "UX_ProductSpaces_Slug",
            table: "ProductSpaces",
            column: "Slug",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ProjectMemberships_UserId",
            table: "ProjectMemberships",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "UX_ProjectMemberships_CurrentInvitedEmail",
            table: "ProjectMemberships",
            columns: new[] { "ProductSpaceId", "NormalizedInvitedEmail" },
            unique: true,
            filter: "[Status] IN (0, 1) AND [NormalizedInvitedEmail] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "UX_ProjectMemberships_CurrentUser",
            table: "ProjectMemberships",
            columns: new[] { "ProductSpaceId", "UserId" },
            unique: true,
            filter: "[Status] IN (0, 1) AND [UserId] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_ReleaseRounds_SelectedSubmissionId",
            table: "ReleaseRounds",
            column: "SelectedSubmissionId");

        migrationBuilder.CreateIndex(
            name: "UX_ReleaseRounds_OneActivePerProductSpace",
            table: "ReleaseRounds",
            column: "ProductSpaceId",
            unique: true,
            filter: "[Status] >= 0 AND [Status] <= 3");

        migrationBuilder.CreateIndex(
            name: "UX_ReleaseRounds_ProductSpaceId_Sequence",
            table: "ReleaseRounds",
            columns: new[] { "ProductSpaceId", "Sequence" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Submissions_UserId",
            table: "Submissions",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "UX_Submissions_ActiveNormalizedName",
            table: "Submissions",
            columns: new[] { "RoundId", "NormalizedName" },
            unique: true,
            filter: "[DeletedAtUtc] IS NULL");

        migrationBuilder.CreateIndex(
            name: "UX_Submissions_ActiveUser",
            table: "Submissions",
            columns: new[] { "RoundId", "UserId" },
            unique: true,
            filter: "[DeletedAtUtc] IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Users_TenantId_NormalizedEmail",
            table: "Users",
            columns: new[] { "TenantId", "NormalizedEmail" });

        migrationBuilder.CreateIndex(
            name: "UX_Users_TenantId_EntraObjectId",
            table: "Users",
            columns: new[] { "TenantId", "EntraObjectId" },
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "FK_AuditEvents_ReleaseRounds_RoundId",
            table: "AuditEvents",
            column: "RoundId",
            principalTable: "ReleaseRounds",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_DrawAudits_ReleaseRounds_RoundId",
            table: "DrawAudits",
            column: "RoundId",
            principalTable: "ReleaseRounds",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_ReleaseRounds_Submissions_SelectedSubmissionId",
            table: "ReleaseRounds",
            column: "SelectedSubmissionId",
            principalTable: "Submissions",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_ReleaseRounds_ProductSpaces_ProductSpaceId",
            table: "ReleaseRounds");

        migrationBuilder.DropForeignKey(
            name: "FK_Submissions_ReleaseRounds_RoundId",
            table: "Submissions");

        migrationBuilder.DropTable(
            name: "AuditEvents");

        migrationBuilder.DropTable(
            name: "DrawAudits");

        migrationBuilder.DropTable(
            name: "IdempotencyRecords");

        migrationBuilder.DropTable(
            name: "ProjectMemberships");

        migrationBuilder.DropTable(
            name: "ProductSpaces");

        migrationBuilder.DropTable(
            name: "ReleaseRounds");

        migrationBuilder.DropTable(
            name: "Submissions");

        migrationBuilder.DropTable(
            name: "Users");
    }
}
