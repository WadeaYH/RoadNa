using RoadNa.Web.Data.Entities;
using RoadNa.Web.Repositories;

namespace RoadNa.Tests.Repositories;

public class NotificationRepositoryTests : RepositoryTest
{
    private static Notification Message(int userId, bool read, DateTime at) =>
        new() { UserId = userId, Kind = "update", Body = "Your report was updated.", IsRead = read, CreatedAt = at };

    [Fact]
    public async Task Unread_messages_are_counted_per_person_and_mark_all_read_clears_them()
    {
        var city = await AddCityAsync("TA");
        var me = await AddUserAsync(city);
        var other = await AddUserAsync(city);
        await using (var seed = As())
        {
            seed.Notifications.AddRange(
                Message(me.Id, false, DateTime.UtcNow), Message(me.Id, false, DateTime.UtcNow), Message(me.Id, true, DateTime.UtcNow),
                Message(other.Id, false, DateTime.UtcNow));
            await seed.SaveChangesAsync();
        }

        await using var db = As();
        var repository = new NotificationRepository(db);
        Assert.Equal(2, await repository.CountUnreadAsync(me.Id));

        await repository.MarkAllReadAsync(me.Id);
        await new UnitOfWork(db).SaveChangesAsync();

        Assert.Equal(0, await repository.CountUnreadAsync(me.Id));
        Assert.Equal(1, await repository.CountUnreadAsync(other.Id)); // someone else's messages are untouched
    }

    [Fact]
    public async Task ListForUser_brings_the_report_with_its_category_for_the_message_picture()
    {
        var city = await AddCityAsync("TA");
        var me = await AddUserAsync(city);
        var category = await AddCategoryAsync();
        var report = await AddReportAsync(city, me, category);
        await using (var seed = As())
        {
            var message = Message(me.Id, false, DateTime.UtcNow);
            message.ReportId = report.Id;
            seed.Notifications.Add(message);
            await seed.SaveChangesAsync();
        }

        await using var db = As();
        var list = await new NotificationRepository(db).ListForUserAsync(me.Id);

        Assert.Equal(category.Name, Assert.Single(list).Report?.Category.Name);
    }

    [Fact]
    public async Task ListForUser_is_newest_first_and_respects_take()
    {
        var city = await AddCityAsync("TA");
        var me = await AddUserAsync(city);
        await using (var seed = As())
        {
            seed.Notifications.AddRange(
                Message(me.Id, true, DateTime.UtcNow.AddHours(-3)),
                Message(me.Id, true, DateTime.UtcNow.AddHours(-1)),
                Message(me.Id, true, DateTime.UtcNow.AddHours(-2)));
            await seed.SaveChangesAsync();
        }

        await using var db = As();
        var list = await new NotificationRepository(db).ListForUserAsync(me.Id, take: 2);

        Assert.Equal(2, list.Count);
        Assert.True(list[0].CreatedAt > list[1].CreatedAt);
    }
}
