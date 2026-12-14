using Vision.Desktop.Effects.Teleport.Crows;
using Vision.Desktop.Effects.Teleport.Styles;

namespace Vision.Desktop.Effects.Teleport;

public static class TeleportStyleCatalog
{
    public static IReadOnlyList<ITeleportStyle> CreateAll() =>
    [
        new BlinkTeleportStyle(),
        new CrowTeleportStyle(new ProceduralCrowSprites()),
        new LightBeamTeleportStyle(),
        new SubstitutionTeleportStyle(),
        new VortexTeleportStyle(),
        new SmokeBurstTeleportStyle(),
        new FlashTeleportStyle(),
        new PortalTeleportStyle(),
        new LeafSwirlTeleportStyle(),
        new ApparitionTeleportStyle(),
        new LightningTeleportStyle(),
        new SpeedTeleportStyle(),
        new DigitalRainTeleportStyle(),
    ];
}
