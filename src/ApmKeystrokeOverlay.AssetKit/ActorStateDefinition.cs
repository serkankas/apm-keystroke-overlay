namespace ApmKeystrokeOverlay.Actors;

public sealed class ActorStateDefinition
{
    public string Name { get; set; } = "default";
    public List<SpriteFrame> Frames { get; set; } = new();
}
