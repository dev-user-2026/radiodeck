using System;
using System.Runtime.InteropServices;

namespace RadioDeck.Services;

public class AdDetector
{
    private int _silenceFrames;
    private int _speechFrames;
    public bool IsAdDetected { get; private set; }

    public void Reset() { _silenceFrames = 0; _speechFrames = 0; IsAdDetected = false; }

    public bool ProcessPcm(IntPtr samples, uint count, float threshold)
    {
        if (samples == IntPtr.Zero || count == 0) return IsAdDetected;
        int len = (int)Math.Min(count * 2, 4096);
        short[] buf = new short[len];
        Marshal.Copy(samples, buf, 0, len);

        double sum = 0;
        for (int i = 0; i < len; i++) { double n = buf[i] / 32768.0; sum += n * n; }
        double rms = Math.Sqrt(sum / len);

        if (rms < 0.015) { _silenceFrames++; return IsAdDetected; }
        if (_silenceFrames >= 3 && rms > threshold) _speechFrames++;
        else if (rms < threshold * 0.85) _speechFrames = Math.Max(0, _speechFrames - 1);

        _silenceFrames = 0;
        IsAdDetected = _speechFrames >= 8;
        return IsAdDetected;
    }
}