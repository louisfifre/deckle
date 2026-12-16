namespace Deckle.Audio.Internal;

internal readonly record struct MicrophoneEndpoint(string Id, string Name);

internal static class MicrophoneEndpointCatalog
{
    public static IReadOnlyList<MicrophoneEndpoint> Active()
    {
        try
        {
            return PortAudioHost.Invoke(() =>
            {
                IReadOnlyList<PortAudioInputDevice> inputs = PortAudioHost.ListInputs();
                var endpoints = new List<MicrophoneEndpoint>(inputs.Count);
                foreach (PortAudioInputDevice input in inputs)
                    endpoints.Add(new MicrophoneEndpoint(input.EndpointId, input.Name));
                return (IReadOnlyList<MicrophoneEndpoint>)endpoints;
            });
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            return [];
        }
    }
}
