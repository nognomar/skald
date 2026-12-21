namespace Skald.Sandbox;

internal static class SandboxShaders
{
    public static byte[] Load(string name)
    {
        using var stream = typeof(SandboxShaders).Assembly.GetManifestResourceStream($"Skald.Sandbox.Shaders.{name}")
                           ?? throw new InvalidOperationException($"Missing embedded shader {name}. Build with the Vulkan SDK installed.");
        var bytes = new byte[checked((int)stream.Length)];
        stream.ReadExactly(bytes);
        return bytes;
    }
}
