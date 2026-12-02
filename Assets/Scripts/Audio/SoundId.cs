/// <summary>
/// Every sound the game plays by name (AudioManager.Play), each with a SoundDefinition in the SoundLibrary. Stored in
/// assets: add new values at the end so the ones above keep their numbers.
/// </summary>
public enum SoundId
{
    None = 0,

    // Menus
    UiHover = 1,
    UiClick = 2,
    UiBack = 3,
    UiError = 4,
    UiOpen = 5,
    UiClose = 6,

    // An item landing on the ground, by rarity
    LootNormal = 7,
    LootMagic = 8,
    LootRare = 9,
    LootLegendary = 10,
    LootUnique = 11,
}

/// <summary>Each with its own volume slider (AudioOptions). Music has its own player (AudioManager.PlayMusic).</summary>
public enum SoundChannel
{
    Effects,
    Interface,
    Ambience,
}
