using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Audio;

namespace Errify.AIIntegration.Infrastructure.AI;

public sealed class FakeAiAudioGenerator : IAiAudioGenerator
{
    private const int SampleRate = 22050;
    private const short BitsPerSample = 16;
    private const short Channels = 1;
    private const int DurationMs = 360;

    public Task<byte[]> GenerateAudioAsync(
        string text,
        string voiceMode,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(GeneratePlayableWav(text, voiceMode));
    }

    public static byte[] GeneratePlayableWav(string text, string voiceMode)
    {
        string key = AudioKeyHasher.ComputeKey(text, voiceMode);
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(key));

        // Deterministic pleasant two-tone chime so browsers decode & play valid PCM WAV in Fake AI mode.
        double baseFreq = 440.0 + (hash[0] % 8) * 25.0;
        double secondFreq = baseFreq * 1.25;

        int totalSamples = (SampleRate * DurationMs) / 1000;
        int dataSize = totalSamples * Channels * (BitsPerSample / 8);
        byte[] wav = new byte[44 + dataSize];

        // RIFF header
        wav[0] = (byte)'R';
        wav[1] = (byte)'I';
        wav[2] = (byte)'F';
        wav[3] = (byte)'F';
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(4, 4), 36 + dataSize);
        wav[8] = (byte)'W';
        wav[9] = (byte)'A';
        wav[10] = (byte)'V';
        wav[11] = (byte)'E';

        // fmt chunk
        wav[12] = (byte)'f';
        wav[13] = (byte)'m';
        wav[14] = (byte)'t';
        wav[15] = (byte)' ';
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(16, 4), 16);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(20, 2), 1); // PCM
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(22, 2), Channels);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(24, 4), SampleRate);
        int byteRate = SampleRate * Channels * (BitsPerSample / 8);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(28, 4), byteRate);
        short blockAlign = (short)(Channels * (BitsPerSample / 8));
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(32, 2), blockAlign);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(34, 2), BitsPerSample);

        // data chunk
        wav[36] = (byte)'d';
        wav[37] = (byte)'a';
        wav[38] = (byte)'t';
        wav[39] = (byte)'a';
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(40, 4), dataSize);

        int halfSamples = totalSamples / 2;
        int fadeSamples = Math.Max(1, SampleRate / 100); // 10ms fade-in/out to prevent clicks

        for (int i = 0; i < totalSamples; i++)
        {
            double t = (double)i / SampleRate;
            double freq = i < halfSamples ? baseFreq : secondFreq;
            double envelope = 1.0;

            if (i < fadeSamples)
            {
                envelope = (double)i / fadeSamples;
            }
            else if (i > totalSamples - fadeSamples)
            {
                envelope = (double)(totalSamples - i) / fadeSamples;
            }

            double sampleValue = Math.Sin(2.0 * Math.PI * freq * t) * 0.22 * envelope;
            short pcm = (short)Math.Clamp(sampleValue * short.MaxValue, short.MinValue, short.MaxValue);
            BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(44 + (i * 2), 2), pcm);
        }

        return wav;
    }
}
