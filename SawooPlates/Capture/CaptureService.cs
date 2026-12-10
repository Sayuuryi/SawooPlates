using System.Collections.Concurrent;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Lumina.Data.Files;
using Dalamud.Interface.ImGuiNotification;
using SawooPlates.Config;
using SawooPlates.Core.History;
using SawooPlates.PortraitEditor.Utils;

namespace SawooPlates.Capture;

/// <summary>Holds the Recent history: adds captures, stores their images and saves history.json.</summary>
public sealed class CaptureService : IDisposable
{
    private const string HistoryFile = "history.json";
    private const string OwnFile = "own-plate.json";

    /// <summary>Image id of your own character, kept without a background so previews can put any background behind it.</summary>
    public static readonly Guid OwnImageId = new("5a700000-0000-4000-8000-00000000a11e");

    private readonly IDalamudPluginInterface _pluginInterface;
    private readonly IPluginLog _log;
    private readonly INotificationManager _notificationManager;
    private readonly PluginConfig _pluginConfig;
    private readonly TextService _textService;
    private readonly CaptureThumbnailService _thumbnails;
    private readonly ITextureProvider _textureProvider;
    private readonly IDataManager _dataManager;
    private readonly ExcelService _excelService;

    // image grabs run in UiBuilder.Draw, where using the D3D11 immediate context is safe
    private readonly ConcurrentQueue<ImageRequest> _imageRequests = new();

    // one image job per entry at a time; a plate opening fires more than one event
    private readonly ConcurrentDictionary<Guid, byte> _imagesInFlight = new();
    private readonly Lock _saveLock = new();
    private CancellationTokenSource? _saveCts;

    private sealed record ImageRequest(Guid Id, Func<BgraImage?> Grab, string PresetCode, uint BannerBg, DateTime GiveUpAt);

    public CaptureService(
        IDalamudPluginInterface pluginInterface,
        IPluginLog log,
        INotificationManager notificationManager,
        PluginConfig pluginConfig,
        TextService textService,
        CaptureThumbnailService thumbnails,
        ITextureProvider textureProvider,
        IDataManager dataManager,
        ExcelService excelService)
    {
        _textureProvider = textureProvider;
        _dataManager = dataManager;
        _excelService = excelService;
        _pluginInterface = pluginInterface;
        _log = log;
        _notificationManager = notificationManager;
        _pluginConfig = pluginConfig;
        _textService = textService;
        _thumbnails = thumbnails;

        History = LoadHistory();
        Own = LoadOwn();
        TrimHistory();
        _pluginInterface.UiBuilder.Draw += ProcessImageRequests;
    }

    /// <summary>Your own Adventurer Plate as it was last opened, or null when it hasn't been opened yet.</summary>
    public CapturedPortrait? Own { get; private set; }

    /// <summary>True once a picture of your own character is stored.</summary>
    public bool HasOwnImage => File.Exists(GetImagePath(OwnImageId));

    /// <summary>Keeps your own plate and character for previews. <paramref name="grabImage"/> runs on the draw thread.</summary>
    public void SetOwn(CapturedPortrait capture, Func<BgraImage?> grabImage)
    {
        Own = capture with { Gear = [], HasImage = false };

        try
        {
            var history = new CaptureHistory();
            history.Add(Own, false, 1);
            File.WriteAllText(OwnPath, history.ToJson());
        }
        catch (Exception ex)
        {
            _log.Warning(ex, "Could not save {file}", OwnFile);
        }

        // no background: the preview draws the background of the code in its place
        if (_imagesInFlight.TryAdd(OwnImageId, 0))
            _imageRequests.Enqueue(new ImageRequest(OwnImageId, grabImage, capture.Preset.ToExportedString(), 0, DateTime.UtcNow.AddSeconds(5)));
    }

    private string OwnPath => Path.Join(_pluginInterface.ConfigDirectory.FullName, OwnFile);

    private CapturedPortrait? LoadOwn()
    {
        try
        {
            return File.Exists(OwnPath) ? CaptureHistory.FromJson(File.ReadAllText(OwnPath)).Entries.FirstOrDefault() : null;
        }
        catch (Exception ex)
        {
            _log.Warning(ex, "Could not read {file}", OwnFile);
            return null;
        }
    }

    public CaptureHistory History { get; }

    public CaptureSettings Settings => _pluginConfig.Capture;

    /// <summary>Raised after a capture was added or moved to the top. Argument: the history entry.</summary>
    public event Action<CapturedPortrait>? Captured;

    public void Dispose()
    {
        _pluginInterface.UiBuilder.Draw -= ProcessImageRequests;
        SaveNow();
    }

    public string GetImagePath(Guid id) => _thumbnails.GetPortraitThumbnailPath(id);

    /// <summary>
    /// Adds a capture to the history. <paramref name="grabImage"/> is called on the draw thread
    /// (retried for a few seconds while it returns null) to store the portrait image.
    /// </summary>
    public CapturedPortrait Add(CapturedPortrait capture, Func<BgraImage?>? grabImage)
    {
        var (result, entry, removed) = History.Add(capture, true, Settings.MaxHistorySize, Settings.NewestPerPlayer);

        foreach (var old in removed)
            DeleteImage(old.Id);

        RemoveExpired();

        if (grabImage != null && (result == AddResult.Added || !entry.HasImage) && _imagesInFlight.TryAdd(entry.Id, 0))
            _imageRequests.Enqueue(new ImageRequest(entry.Id, grabImage, entry.Preset.ToExportedString(), entry.Preset.BannerBg, DateTime.UtcNow.AddSeconds(5)));

        _log.Debug("Captured portrait of {name} ({source}, {result})", entry.Name, entry.Source.ToString(), result.ToString());

        ScheduleSave();
        Captured?.Invoke(entry);
        return entry;
    }

    /// <summary>Fills in the gear of an entry once the portrait model has loaded.</summary>
    public void SetGear(Guid id, List<GearPiece> gear)
    {
        if (History.SetGear(id, gear))
            ScheduleSave();
    }

    public void Remove(Guid id)
    {
        if (History.Remove(id))
        {
            DeleteImage(id);
            ScheduleSave();
        }
    }

    public void ClearAll()
    {
        foreach (var entry in History.Entries)
            DeleteImage(entry.Id);

        History.Clear();
        ScheduleSave();
    }

    /// <summary>Applies changed Recent settings: size, one entry per player, and how long entries stay.</summary>
    public void TrimHistory()
    {
        foreach (var old in History.Trim(Settings.MaxHistorySize))
            DeleteImage(old.Id);

        if (Settings.NewestPerPlayer)
        {
            foreach (var old in History.KeepNewestPerPlayer())
                DeleteImage(old.Id);
        }

        RemoveExpired();
        ScheduleSave();
    }

    /// <summary>Drops entries not seen for longer than the setting allows.</summary>
    private void RemoveExpired()
    {
        if (Settings.MaxAgeDays <= 0)
            return;

        var removed = History.RemoveOlderThan(DateTimeOffset.UtcNow.AddDays(-Settings.MaxAgeDays));
        foreach (var old in removed)
            DeleteImage(old.Id);

        if (removed.Count > 0)
            ScheduleSave();
    }

    public void Notify(string text, NotificationType type = NotificationType.Success)
    {
        _notificationManager.AddNotification(new Notification
        {
            Title = "Sawoo Plates",
            Content = text,
            Type = type,
        });
    }

    /// <summary>The portrait drawn over its BannerBg image, or null when there is no background to add.</summary>
    private BgraImage? AddBackground(BgraImage portrait, uint bannerBg)
    {
        if (bannerBg == 0 || !_excelService.TryGetRow<BannerBg>(bannerBg, out var row) || row.Image == 0
            || !_textureProvider.TryGetIconPath((uint)row.Image, out var path)
            || _dataManager.GetFile<TexFile>(path) is not { } tex)
        {
            return null;
        }

        var background = BgraImage.FromTexFile(tex);
        background.Resize(portrait.Width, portrait.Height);
        background.CompositeLayers(portrait);
        return background;
    }

    private void ProcessImageRequests()
    {
        var count = _imageRequests.Count;
        for (var i = 0; i < count && _imageRequests.TryDequeue(out var request); i++)
        {
            BgraImage? image = null;
            try
            {
                image = request.Grab();
            }
            catch (Exception ex)
            {
                _log.Warning(ex, "Could not read portrait image");
                _imagesInFlight.TryRemove(request.Id, out _);
                continue;
            }

            if (image == null)
            {
                if (DateTime.UtcNow < request.GiveUpAt)
                    _imageRequests.Enqueue(request); // texture not loaded yet, try again next frame
                else
                    _imagesInFlight.TryRemove(request.Id, out _);
                continue;
            }

            var path = GetImagePath(request.Id);
            var embed = request.PresetCode;

            _ = Task.Run(() =>
            {
                var temp = path + ".tmp";
                try
                {
                    // the game draws the background separately; put it under the character so the saved image matches the plate
                    using var withBackground = AddBackground(image, request.BannerBg);

                    // write next to the target and swap it in, so a thumbnail being read never blocks the save
                    (withBackground ?? image).SaveAsPng(temp, embed);
                    File.Move(temp, path, overwrite: true);
                    _thumbnails.Invalidate(request.Id);

                    var entry = History.Entries.FirstOrDefault(e => e.Id == request.Id);
                    if (entry != null)
                    {
                        entry.HasImage = true;
                        ScheduleSave();
                    }
                }
                catch (Exception ex)
                {
                    _log.Warning(ex, "Could not save portrait image");
                    try { File.Delete(temp); } catch { /* best effort */ }
                }
                finally
                {
                    image.Dispose();
                    _imagesInFlight.TryRemove(request.Id, out _);
                }
            });
        }
    }

    private void DeleteImage(Guid id)
    {
        try
        {
            var path = GetImagePath(id);
            if (File.Exists(path))
                File.Delete(path);
            _thumbnails.Invalidate(id);
        }
        catch (Exception ex)
        {
            _log.Warning(ex, "Could not delete capture image {id}", id);
        }
    }

    private string HistoryPath => Path.Join(_pluginInterface.ConfigDirectory.FullName, HistoryFile);

    private CaptureHistory LoadHistory()
    {
        try
        {
            if (File.Exists(HistoryPath))
                return CaptureHistory.FromJson(File.ReadAllText(HistoryPath));
        }
        catch (Exception ex)
        {
            _log.Error(ex, "Could not read {file}, starting with an empty history", HistoryFile);
            try { File.Copy(HistoryPath, HistoryPath + ".broken", true); } catch { /* best effort */ }
        }

        return new CaptureHistory();
    }

    private void ScheduleSave()
    {
        lock (_saveLock)
        {
            _saveCts?.Cancel();
            _saveCts = new CancellationTokenSource();
            var token = _saveCts.Token;

            _ = Task.Delay(1000, token).ContinueWith(t =>
            {
                if (!t.IsCanceled)
                    SaveNow();
            }, TaskScheduler.Default);
        }
    }

    private void SaveNow()
    {
        lock (_saveLock)
        {
            try
            {
                Directory.CreateDirectory(_pluginInterface.ConfigDirectory.FullName);
                Dalamud.Utility.FilesystemUtil.WriteAllTextSafe(HistoryPath, History.ToJson());
            }
            catch (Exception ex)
            {
                _log.Error(ex, "Could not save {file}", HistoryFile);
            }
        }
    }
}
