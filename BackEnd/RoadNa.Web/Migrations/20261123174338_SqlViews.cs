using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RoadNa.Web.Migrations
{
    /// <inheritdoc />
    public partial class SqlViews : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The worked-out figures from DataBase/database-data.js: views instead of stored columns.
            migrationBuilder.Sql(
@"CREATE VIEW [vw_team_status] AS SELECT t.[id] AS team_id, d.[municipality_id],
  CASE WHEN EXISTS (SELECT 1 FROM [work_order] w WHERE w.[team_id] = t.[id] AND w.[status] IN ('on_way','arrived','in_progress')) THEN 'busy' ELSE 'free' END AS status
  FROM [team] t JOIN [department] d ON d.[id] = t.[department_id];");

            migrationBuilder.Sql(
@"CREATE VIEW [vw_work_order_due] AS SELECT w.[id] AS work_order_id,
  COALESCE((SELECT TOP 1 e.[new_due_at] FROM [deadline_extension] e WHERE e.[work_order_id] = w.[id] ORDER BY e.[created_at] DESC), w.[due_at]) AS due_at,
  (SELECT COUNT(*) FROM [work_check] k WHERE k.[work_order_id] = w.[id] AND k.[decision] = 'sent_back') AS rework_count
  FROM [work_order] w;");

            migrationBuilder.Sql(
@"CREATE VIEW [vw_escalation_open] AS SELECT e.* FROM [escalation] e WHERE NOT EXISTS (SELECT 1 FROM [escalation_decision] d WHERE d.[escalation_id] = e.[id]);");

            migrationBuilder.Sql(
@"CREATE VIEW [vw_proposal_status] AS SELECT p.[id] AS proposal_id,
  CASE WHEN EXISTS (SELECT 1 FROM [proposal_decision] d WHERE d.[proposal_id] = p.[id]) THEN 'decided' WHEN p.[closes_at] <= SYSUTCDATETIME() THEN 'closed' ELSE 'open' END AS status
  FROM [proposal] p;");

            migrationBuilder.Sql(
@"CREATE VIEW [vw_department_money] AS SELECT b.[department_id], b.[year], b.[amount]
  + COALESCE((SELECT SUM(x.[amount]) FROM [budget_transfer] x WHERE x.[to_department_id] = b.[department_id] AND x.[year] = b.[year]), 0)
  - COALESCE((SELECT SUM(x.[amount]) FROM [budget_transfer] x WHERE x.[from_department_id] = b.[department_id] AND x.[year] = b.[year]), 0) AS budget,
  COALESCE((SELECT SUM(c.[amount]) FROM [work_cost] c JOIN [work_order] w ON w.[id] = c.[work_order_id] JOIN [team] t ON t.[id] = w.[team_id]
    WHERE t.[department_id] = b.[department_id] AND YEAR(c.[recorded_at]) = b.[year]), 0) AS spent
  FROM [budget] b;");

            migrationBuilder.Sql(
@"CREATE VIEW [vw_volunteer_ad_places] AS SELECT a.[id] AS ad_id, a.[spots],
  (SELECT COUNT(*) FROM [volunteer_application] v WHERE v.[ad_id] = a.[id] AND v.[status] = 'accepted') AS filled
  FROM [volunteer_ad] a;");

            migrationBuilder.Sql(
@"CREATE VIEW [vw_report_closed] AS SELECT e.[report_id], MAX(e.[created_at]) AS closed_at FROM [report_event] e WHERE e.[event_type] = 'closed' GROUP BY e.[report_id];");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP VIEW [vw_report_closed]");
            migrationBuilder.Sql("DROP VIEW [vw_volunteer_ad_places]");
            migrationBuilder.Sql("DROP VIEW [vw_department_money]");
            migrationBuilder.Sql("DROP VIEW [vw_proposal_status]");
            migrationBuilder.Sql("DROP VIEW [vw_escalation_open]");
            migrationBuilder.Sql("DROP VIEW [vw_work_order_due]");
            migrationBuilder.Sql("DROP VIEW [vw_team_status]");
        }
    }
}
