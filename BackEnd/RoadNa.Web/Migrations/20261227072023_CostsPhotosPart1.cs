using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RoadNa.Web.Migrations
{
    /// <summary>
    /// Corrected and cancelled costs, photos shown on the home page, and photos taken out of a message.
    /// Going back loses nothing: Down writes what the seven columns said into the table <c>going_back_20261227</c>, and the next Up reads it and drops it.
    /// </summary>
    public partial class CostsPhotosPart1 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_job_message_body",
                table: "job_message");

            migrationBuilder.AddColumn<DateTime>(
                name: "public_at",
                table: "work_photo",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "public_by_id",
                table: "work_photo",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "replaced_by_id",
                table: "work_cost",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "void_reason",
                table: "work_cost",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "voided_at",
                table: "work_cost",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "voided_by_id",
                table: "work_cost",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "photo_removed_at",
                table: "job_message",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_work_photo_public_by_id",
                table: "work_photo",
                column: "public_by_id");

            migrationBuilder.AddCheckConstraint(
                name: "CK_work_photo_public",
                table: "work_photo",
                sql: "([public_at] IS NULL AND [public_by_id] IS NULL) OR ([public_at] IS NOT NULL AND [public_by_id] IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_work_cost_voided_by_id",
                table: "work_cost",
                column: "voided_by_id");

            migrationBuilder.CreateIndex(
                name: "UQ_work_cost_replaced_by_id",
                table: "work_cost",
                column: "replaced_by_id",
                unique: true,
                filter: "[replaced_by_id] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_work_cost_voided",
                table: "work_cost",
                sql: "([voided_at] IS NULL AND [voided_by_id] IS NULL AND [void_reason] IS NULL AND [replaced_by_id] IS NULL) OR ([voided_at] IS NOT NULL AND [voided_by_id] IS NOT NULL AND [void_reason] IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_job_message_body",
                table: "job_message",
                sql: "[body] <> '' OR [photo_url] IS NOT NULL OR [photo_removed_at] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_work_cost_replaced_by_id",
                table: "work_cost",
                column: "replaced_by_id",
                principalTable: "work_cost",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_work_cost_voided_by_id",
                table: "work_cost",
                column: "voided_by_id",
                principalTable: "app_user",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_work_photo_public_by_id",
                table: "work_photo",
                column: "public_by_id",
                principalTable: "app_user",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // Only after somebody went back and comes forward again: everything is put where it was.
            migrationBuilder.Sql(
@"IF OBJECT_ID(N'[going_back_20261227]') IS NOT NULL
BEGIN
  UPDATE c SET [voided_at] = g.[at], [voided_by_id] = g.[by_id], [void_reason] = g.[words], [replaced_by_id] = g.[other_id], [amount] = g.[amount]
    FROM [work_cost] c JOIN [going_back_20261227] g ON g.[kind] = 'cost' AND g.[row_id] = c.[id];
  UPDATE p SET [public_at] = g.[at], [public_by_id] = g.[by_id]
    FROM [work_photo] p JOIN [going_back_20261227] g ON g.[kind] = 'photo' AND g.[row_id] = p.[id];
  UPDATE m SET [photo_removed_at] = g.[at], [body] = CASE WHEN g.[words] = N'' THEN N'' ELSE m.[body] END
    FROM [job_message] m JOIN [going_back_20261227] g ON g.[kind] = 'message' AND g.[row_id] = m.[id];
  DROP TABLE [going_back_20261227];
END");

            // Only the lines that are valid now count (the same rule as Repositories/CostRules.cs).
            migrationBuilder.Sql(
@"ALTER VIEW [vw_department_money] AS SELECT b.[department_id], b.[year], b.[amount]
  + COALESCE((SELECT SUM(x.[amount]) FROM [budget_transfer] x WHERE x.[to_department_id] = b.[department_id] AND x.[year] = b.[year]), 0)
  - COALESCE((SELECT SUM(x.[amount]) FROM [budget_transfer] x WHERE x.[from_department_id] = b.[department_id] AND x.[year] = b.[year]), 0) AS budget,
  COALESCE((SELECT SUM(c.[amount]) FROM [work_cost] c JOIN [work_order] w ON w.[id] = c.[work_order_id] JOIN [team] t ON t.[id] = w.[team_id]
    WHERE t.[department_id] = b.[department_id] AND YEAR(c.[recorded_at]) = b.[year] AND c.[voided_at] IS NULL), 0) AS spent
  FROM [budget] b;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
@"ALTER VIEW [vw_department_money] AS SELECT b.[department_id], b.[year], b.[amount]
  + COALESCE((SELECT SUM(x.[amount]) FROM [budget_transfer] x WHERE x.[to_department_id] = b.[department_id] AND x.[year] = b.[year]), 0)
  - COALESCE((SELECT SUM(x.[amount]) FROM [budget_transfer] x WHERE x.[from_department_id] = b.[department_id] AND x.[year] = b.[year]), 0) AS budget,
  COALESCE((SELECT SUM(c.[amount]) FROM [work_cost] c JOIN [work_order] w ON w.[id] = c.[work_order_id] JOIN [team] t ON t.[id] = w.[team_id]
    WHERE t.[department_id] = b.[department_id] AND YEAR(c.[recorded_at]) = b.[year]), 0) AS spent
  FROM [budget] b;");

            // The older version does not know these columns. A corrected cost would count there again, so it stands at 0 until the next Up;
            // a message that was only a photo needs words there, so it says "Photo removed".
            migrationBuilder.Sql(
@"CREATE TABLE [going_back_20261227] ([kind] varchar(8) NOT NULL, [row_id] int NOT NULL, [at] datetime2 NOT NULL, [by_id] int NULL,
  [words] nvarchar(500) NULL, [other_id] int NULL, [amount] decimal(12,2) NULL, CONSTRAINT [PK_going_back_20261227] PRIMARY KEY ([kind], [row_id]));");
            migrationBuilder.Sql(
@"INSERT [going_back_20261227] ([kind], [row_id], [at], [by_id], [words], [other_id], [amount])
  SELECT 'cost', [id], [voided_at], [voided_by_id], [void_reason], [replaced_by_id], [amount] FROM [work_cost] WHERE [voided_at] IS NOT NULL
  UNION ALL SELECT 'photo', [id], [public_at], [public_by_id], NULL, NULL, NULL FROM [work_photo] WHERE [public_at] IS NOT NULL
  UNION ALL SELECT 'message', [id], [photo_removed_at], NULL, [body], NULL, NULL FROM [job_message] WHERE [photo_removed_at] IS NOT NULL;
UPDATE [work_cost] SET [amount] = 0 WHERE [voided_at] IS NOT NULL;
UPDATE [job_message] SET [body] = N'Photo removed' WHERE [photo_removed_at] IS NOT NULL AND [body] = N'';");

            migrationBuilder.DropForeignKey(
                name: "FK_work_cost_replaced_by_id",
                table: "work_cost");

            migrationBuilder.DropForeignKey(
                name: "FK_work_cost_voided_by_id",
                table: "work_cost");

            migrationBuilder.DropForeignKey(
                name: "FK_work_photo_public_by_id",
                table: "work_photo");

            migrationBuilder.DropIndex(
                name: "IX_work_photo_public_by_id",
                table: "work_photo");

            migrationBuilder.DropCheckConstraint(
                name: "CK_work_photo_public",
                table: "work_photo");

            migrationBuilder.DropIndex(
                name: "IX_work_cost_voided_by_id",
                table: "work_cost");

            migrationBuilder.DropIndex(
                name: "UQ_work_cost_replaced_by_id",
                table: "work_cost");

            migrationBuilder.DropCheckConstraint(
                name: "CK_work_cost_voided",
                table: "work_cost");

            migrationBuilder.DropCheckConstraint(
                name: "CK_job_message_body",
                table: "job_message");

            migrationBuilder.DropColumn(
                name: "public_at",
                table: "work_photo");

            migrationBuilder.DropColumn(
                name: "public_by_id",
                table: "work_photo");

            migrationBuilder.DropColumn(
                name: "replaced_by_id",
                table: "work_cost");

            migrationBuilder.DropColumn(
                name: "void_reason",
                table: "work_cost");

            migrationBuilder.DropColumn(
                name: "voided_at",
                table: "work_cost");

            migrationBuilder.DropColumn(
                name: "voided_by_id",
                table: "work_cost");

            migrationBuilder.DropColumn(
                name: "photo_removed_at",
                table: "job_message");

            migrationBuilder.AddCheckConstraint(
                name: "CK_job_message_body",
                table: "job_message",
                sql: "[body] <> '' OR [photo_url] IS NOT NULL");
        }
    }
}
