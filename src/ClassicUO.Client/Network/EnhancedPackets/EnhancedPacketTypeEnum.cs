namespace ClassicUO.Network;

public enum EnhancedPacketType : ushort
{
    None,
    EnableEnhancedPacket,
    TazUO_Identifier,
    DisableFeatures,
    MobileScale,

    /// <summary>Frost and Ember's own: the harmful effects on a creature. Far from TazUO's numbers, so they can't clash.</summary>
    CreatureDebuffs = 0x4645,

    /// <summary>Also our own: which items would add to the player's transmogrify wardrobe</summary>
    TransmogrifyLooks = 0x4646,

    /// <summary>Also our own: a piece of the map that the server's world editor changed</summary>
    MapBlock = 0x4647,

    /// <summary>Also our own: how things stand with the world editor, after each of its requests</summary>
    MapEditorState = 0x4648,

    /// <summary>Also our own: the land that a paper map about to open belongs to</summary>
    PaperMapLand = 0x4649,

    /// <summary>Also our own: places the character has discovered, for the world map</summary>
    MapPlaces = 0x464A,

    /// <summary>Also our own: what the world map marks by itself, such as the character's house, and what the party shows</summary>
    MapMarks = 0x464B
}
