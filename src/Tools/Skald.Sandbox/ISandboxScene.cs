namespace Skald.Sandbox;

/// <summary>
/// A selectable demo scenario. Dispose its GPU resources before the renderer.
/// </summary>
internal interface ISandboxScene : IDisposable
{
    /// <summary>Renders one frame; returns true if a frame was presented.</summary>
    bool Draw(int width, int height);
}
