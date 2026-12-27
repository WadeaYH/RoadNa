using Microsoft.Extensions.Options;
using RoadNa.Web.Infrastructure;
using RoadNa.Web.Infrastructure.Options;
using RoadNa.Web.Repositories;
using RoadNa.Web.Services.Ai;
using RoadNa.Web.Services.Common;
using RoadNa.Web.Services.Uploads;
using RoadNa.Web.Services.Work;

namespace RoadNa.Web.Services.Fleet;

/// <summary>What the model reads in the photos of a vehicle. Null everywhere: it could not tell. The page says it in words; nobody's field changes by it.</summary>
/// <param name="IsVehicle">False: the photo shows something else.</param>
public sealed record VehicleLook(bool? IsVehicle, string? Kind, string? KindName, string? Plate, bool PlateAsked);

/// <summary>
/// The model on our own machine looks at the photos of a vehicle and suggests its kind and its plate. Switched off until AI_READS_VEHICLE_PHOTOS is true.
/// Nothing waits for it: a vehicle is saved with or without an answer.
/// </summary>
public interface IVehicleLookService
{
    bool On { get; }
    /// <summary>Photos of a form that is not saved yet. They are not kept.</summary>
    Task<Result<VehicleLook>> LookAsync(int actorId, IFormFile? photo, IFormFile? platePhoto, CancellationToken cancel = default);
    /// <summary>The photos a vehicle has already.</summary>
    Task<Result<VehicleLook>> LookAsync(int actorId, int vehicleId, CancellationToken cancel = default);
}

public sealed class VehicleLookService(IAiClient ai, ICrewChanges changes, IVehicleRepository vehicles, IVehiclePhotoFiles files, IOptions<AiServiceOptions> settings, IOptions<UploadOptions> uploads) : IVehicleLookService
{
    private const string NoAnswer = "The AI could not look at the photos now. Check them yourself.";

    public bool On => settings.Value.ReadsVehiclePhotos && settings.Value.Configured;

    public async Task<Result<VehicleLook>> LookAsync(int actorId, IFormFile? photo, IFormFile? platePhoto, CancellationToken cancel = default) =>
        await changes.WhoAsync(actorId) is { Everything: true } ? await AskAsync(await ReadAsync(photo, cancel), await ReadAsync(platePhoto, cancel), cancel) : Result<VehicleLook>.Fail(CrewChanges.ManagerOnly);

    public async Task<Result<VehicleLook>> LookAsync(int actorId, int vehicleId, CancellationToken cancel = default)
    {
        if (await changes.WhoAsync(actorId) is not { Everything: true } me) return Result<VehicleLook>.Fail(CrewChanges.ManagerOnly);
        if (await vehicles.FindInCityAsync(me.CityId, vehicleId) is null) return Result<VehicleLook>.Fail("Vehicle not found.");
        var photos = (await vehicles.ListPhotosAsync(vehicleId)).OrderBy(p => p.Id).ToList();
        return await AskAsync(await OpenAsync(photos.Find(p => p.Kind == Statuses.VehiclePhotoKind.Vehicle)?.FileKey, cancel), await OpenAsync(photos.Find(p => p.Kind == Statuses.VehiclePhotoKind.Plate)?.FileKey, cancel), cancel);
    }

    private async Task<Result<VehicleLook>> AskAsync(byte[]? vehicle, byte[]? plate, CancellationToken cancel)
    {
        if (!On || vehicle is null && plate is null) return Result<VehicleLook>.Fail(NoAnswer);
        if (await ai.ReadVehicleAsync(new AiVehicleRequest(vehicle, plate), cancel) is not { } said) return Result<VehicleLook>.Fail(NoAnswer);
        // Not trusted as it is: only words we know, and a plate that could be one.
        var kind = said.Vehicle == "yes" && Statuses.VehicleKind.All.Contains(said.Kind) ? said.Kind : null;
        var number = said.Plate is { Length: >= 3 and <= 20 } text && text.All(c => char.IsAsciiDigit(c) || c is '-' or ' ') ? text : null;
        return Result<VehicleLook>.Ok(new VehicleLook(said.Vehicle switch { "yes" => true, "no" => false, _ => null }, kind, kind is null ? null : CrewText.Vehicle(kind).Name, plate is null ? null : number, plate is not null));
    }

    private async Task<byte[]?> ReadAsync(IFormFile? photo, CancellationToken cancel)
    {
        if (photo is null) return null;
        await using var stream = photo.OpenReadStream();
        var read = await PhotoStorage.ReadAsync(stream, photo.FileName, uploads.Value, cancel);
        return read.Succeeded ? read.Value.Bytes : null;
    }

    private async Task<byte[]?> OpenAsync(string? key, CancellationToken cancel)
    {
        if (key is null || files.Open(key) is not { } photo) return null;
        await using var content = photo.Content;
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancel);
        return buffer.ToArray();
    }
}
