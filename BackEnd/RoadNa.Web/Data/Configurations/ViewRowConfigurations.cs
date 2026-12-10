using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Views;

namespace RoadNa.Web.Data.Configurations;

// The views are created by the SqlViews migration; here they are only mapped so they can be queried.
public class DepartmentMoneyRowConfiguration : IEntityTypeConfiguration<DepartmentMoneyRow>
{
    public void Configure(EntityTypeBuilder<DepartmentMoneyRow> b)
    {
        b.HasNoKey().ToView("vw_department_money");
        b.Property(x => x.DepartmentId).HasColumnName("department_id");
        b.Property(x => x.Year).HasColumnName("year");
        b.Property(x => x.Budget).HasColumnName("budget").HasColumnType("decimal(14,2)");
        b.Property(x => x.Spent).HasColumnName("spent").HasColumnType("decimal(14,2)");
    }
}

public class WorkOrderDueRowConfiguration : IEntityTypeConfiguration<WorkOrderDueRow>
{
    public void Configure(EntityTypeBuilder<WorkOrderDueRow> b)
    {
        b.HasNoKey().ToView("vw_work_order_due");
        b.Property(x => x.WorkOrderId).HasColumnName("work_order_id");
        b.Property(x => x.DueAt).HasColumnName("due_at");
        b.Property(x => x.ReworkCount).HasColumnName("rework_count");
    }
}

public class TeamStatusRowConfiguration : IEntityTypeConfiguration<TeamStatusRow>
{
    public void Configure(EntityTypeBuilder<TeamStatusRow> b)
    {
        b.HasNoKey().ToView("vw_team_status");
        b.Property(x => x.TeamId).HasColumnName("team_id");
        b.Property(x => x.MunicipalityId).HasColumnName("municipality_id");
        b.Property(x => x.Status).HasColumnName("status");
    }
}

public class VolunteerAdPlacesRowConfiguration : IEntityTypeConfiguration<VolunteerAdPlacesRow>
{
    public void Configure(EntityTypeBuilder<VolunteerAdPlacesRow> b)
    {
        b.HasNoKey().ToView("vw_volunteer_ad_places");
        b.Property(x => x.AdId).HasColumnName("ad_id");
        b.Property(x => x.Spots).HasColumnName("spots");
        b.Property(x => x.Filled).HasColumnName("filled");
    }
}

public class ReportClosedRowConfiguration : IEntityTypeConfiguration<ReportClosedRow>
{
    public void Configure(EntityTypeBuilder<ReportClosedRow> b)
    {
        b.HasNoKey().ToView("vw_report_closed");
        b.Property(x => x.ReportId).HasColumnName("report_id");
        b.Property(x => x.ClosedAt).HasColumnName("closed_at");
    }
}
