using RoadNa.Web.Services.Notifications;

namespace RoadNa.Tests.Services;

public class NotificationServiceTests : ServiceTest
{
    [Fact]
    public async Task Messages_are_listed_counted_and_marked_read()
    {
        var w = await SetUpWorldAsync();
        var service = Get<INotificationService>();
        service.Send(w.Resident.Id, null, NotificationKinds.Received, "First");
        service.Send(w.Resident.Id, null, NotificationKinds.Fixed, "Second");
        service.Send(w.Reviewer.Id, null, NotificationKinds.Received, "Not mine");
        await Get<RoadNa.Web.Repositories.IUnitOfWork>().SaveChangesAsync();

        Assert.Equal(2, await service.CountUnreadAsync(w.Resident.Id));
        Assert.Equal(2, (await service.ListAsync(w.Resident.Id)).Count);

        await service.MarkAllReadAsync(w.Resident.Id);

        Assert.Equal(0, await service.CountUnreadAsync(w.Resident.Id));
        Assert.Equal(1, await service.CountUnreadAsync(w.Reviewer.Id));
    }

    [Fact]
    public async Task A_long_message_is_cut_to_fit_the_column()
    {
        var w = await SetUpWorldAsync();
        var service = Get<INotificationService>();
        service.Send(w.Resident.Id, null, NotificationKinds.Rejected, new string('x', 500));

        await Get<RoadNa.Web.Repositories.IUnitOfWork>().SaveChangesAsync();

        Assert.Equal(300, (await service.ListAsync(w.Resident.Id)).Single().Body.Length);
    }
}
