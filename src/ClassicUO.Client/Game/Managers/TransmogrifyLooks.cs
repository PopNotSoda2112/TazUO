#nullable enable
using System.Collections.Generic;
using ClassicUO.Game.GameObjects;
using ClassicUO.IO;
using ClassicUO.Network;

namespace ClassicUO.Game.Managers;

/// <summary>
/// Which items have a look the player's wardrobe doesn't hold yet. Only the server knows, so items are asked about as they
/// are drawn, once each, and again after their tooltip or the wardrobe changes. Stays quiet until the server has said it
/// answers (<see cref="ReadAnswer"/>), so other servers are never asked. Main thread only.
/// </summary>
public sealed class TransmogrifyLooks
{
    /// <summary>The most items one request holds; the server reads no more</summary>
    public const int MAX_ITEMS = 100;

    private readonly record struct Look(bool IsNew, bool NeedsAsking);

    private readonly Dictionary<uint, Look> _looks = new();
    private readonly HashSet<uint> _toAsk = new();
    private readonly List<uint> _request = new(MAX_ITEMS);

    // What the server was last told; it starts out asking
    private bool _skipsQuestion;

    /// <summary>Whether this server has said it knows about transmogrify</summary>
    public bool IsSupported { get; private set; }

    /// <summary>Whether transmogrifying the item would add to the wardrobe. Cheap enough to call per frame.</summary>
    /// <param name="item">An item being drawn</param>
    /// <returns>The server's last answer, or false until there is one.</returns>
    public bool IsNew(Item item) =>
        IsSupported && (item.ItemData.IsWearable || item.ItemData.IsWeapon) && IsNew(item.Serial);

    /// <summary>The same for a serial that is known to be gear</summary>
    /// <param name="serial">The item's serial</param>
    /// <returns>The server's last answer, or false until there is one.</returns>
    internal bool IsNew(uint serial)
    {
        if (_looks.TryGetValue(serial, out Look look) && !look.NeedsAsking)
            return look.IsNew;

        // The old answer stays until the new one arrives, so a glow doesn't flicker
        _looks[serial] = look with { NeedsAsking = false };
        _toAsk.Add(serial);

        return look.IsNew;
    }

    /// <summary>Asks about the item again the next time it is drawn</summary>
    /// <param name="serial">An item whose tooltip changed</param>
    public void Refresh(uint serial)
    {
        if (_looks.TryGetValue(serial, out Look look))
            _looks[serial] = look with { NeedsAsking = true };
    }

    /// <summary>Drops what is known about an item that is gone</summary>
    /// <param name="serial">The item's serial</param>
    public void Remove(uint serial)
    {
        _looks.Remove(serial);
        _toAsk.Remove(serial);
    }

    /// <summary>Forgets everything, the server's support included</summary>
    public void Clear()
    {
        _looks.Clear();
        _toAsk.Clear();
        _skipsQuestion = false;
        IsSupported = false;
    }

    /// <summary>Sends the questions gathered since the last call</summary>
    public void SendRequests()
    {
        while (_toAsk.Count > 0)
            AsyncNetClient.Socket.Send_TransmogrifyLooksRequest(TakeRequest());
    }

    /// <summary>Tells the server about the player's choice when it has changed. Meant to be called every frame.</summary>
    /// <param name="skipsQuestion">Whether to consume items without asking first</param>
    public void SendOptions(bool skipsQuestion)
    {
        if (OptionsChanged(skipsQuestion))
            AsyncNetClient.Socket.Send_TransmogrifyOptions(skipsQuestion);
    }

    /// <summary>Whether the server still has to be told about a choice; it then counts as told</summary>
    /// <param name="skipsQuestion">Whether to consume items without asking first</param>
    /// <returns>True once for each change, and never before the server is known to support this.</returns>
    internal bool OptionsChanged(bool skipsQuestion)
    {
        if (!IsSupported || skipsQuestion == _skipsQuestion)
            return false;

        _skipsQuestion = skipsQuestion;

        return true;
    }

    /// <summary>Takes the next items to ask about</summary>
    /// <returns>At most <see cref="MAX_ITEMS"/> serials, in a list that the next call reuses.</returns>
    internal List<uint> TakeRequest()
    {
        _request.Clear();

        foreach (uint serial in _toAsk)
        {
            _request.Add(serial);

            if (_request.Count == MAX_ITEMS)
                break;
        }

        foreach (uint serial in _request)
            _toAsk.Remove(serial);

        return _request;
    }

    /// <summary>
    /// Reads the server's packet: a count, then a serial and a yes or no for each. Without items it means that the server
    /// supports this, or that the wardrobe has changed and every answer is out of date.
    /// </summary>
    /// <param name="reader">The packet, after its header</param>
    public void ReadAnswer(ref StackDataReader reader)
    {
        IsSupported = true;
        int count = reader.ReadUInt8();

        if (count == 0)
        {
            foreach (uint serial in (uint[])[.. _looks.Keys])
                Refresh(serial);

            return;
        }

        for (int i = 0; i < count && reader.Remaining >= 5; i++)
        {
            uint serial = reader.ReadUInt32BE();
            bool isNew = reader.ReadUInt8() != 0;

            if (_looks.TryGetValue(serial, out Look look))
                _looks[serial] = look with { IsNew = isNew };
        }
    }
}
