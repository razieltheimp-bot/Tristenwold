"""
The open sea, made from nothing but noise: the long roll of the swell, each wave rising, cresting and running back as a
wash, now and then one breaking with a white hiss, and the low growl of deep water under it all. No recordings are
used. The loop is seamless: every noise is shaped in the frequency domain over the whole length (so it wraps round on
itself), and every wave that runs past the end comes round again at the start.

    python tools/make_sea_ambience.py            # writes game/assets/audio/amb/sea.ogg (ffmpeg with libvorbis on the PATH)
    python tools/make_sea_ambience.py --wav      # writes sea.wav beside it instead, no ffmpeg wanted

Needs numpy. The game plays amb/sea at sea, aboard any vessel on the water, and along the beaches.
"""

import argparse
import os
import subprocess
import sys
import tempfile
import wave

import numpy as np

RATE = 44100
SECONDS = 48
SEED = 1798  # the year of the first chart of the Teeth, near enough
OUT = os.path.join(os.path.dirname(__file__), "..", "game", "assets", "audio", "amb")


def shaped_noise(rng, n, shape):
    """White noise coloured by a spectral shape (a function of frequency in Hz), circular over n samples."""
    spec = np.fft.rfft(rng.standard_normal(n))
    f = np.fft.rfftfreq(n, 1 / RATE)
    spec *= shape(np.maximum(f, 1.0))
    out = np.fft.irfft(spec, n)
    return out / np.sqrt(np.mean(out ** 2))


def band(lo, hi, tilt):
    """A band between lo and hi Hz with soft shoulders, falling as 1/f**tilt across it (tilt 1 is brown, 0.5 pink)."""
    def shape(f):
        rise = 1 / (1 + (lo / f) ** 4)
        fall = 1 / (1 + (f / hi) ** 4)
        return rise * fall / f ** tilt
    return shape


def wave_envelope(n, starts, rise, crest, wash, rng):
    """One envelope with a wave at each start: a slow rise to its crest, then a long falling wash. Wraps round the loop."""
    env = np.zeros(n)
    for s in starts:
        r = rise * rng.uniform(0.75, 1.3)
        w = wash * rng.uniform(0.7, 1.4)
        height = rng.uniform(0.55, 1.0)
        length = int((r + crest + w) * RATE)
        t = np.arange(length) / RATE
        shape = np.where(t < r, np.sin(np.pi / 2 * t / r) ** 2,  # the rise
                         np.where(t < r + crest, 1.0,  # the crest
                                  np.exp(-3.2 * (t - r - crest) / w)))  # and the wash running back
        idx = (int(s * RATE) + np.arange(length)) % n
        env[idx] += height * shape
    return env


def wave_times(rng, every, jitter):
    """Wave starts round the loop, about every so many seconds."""
    times, t = [], rng.uniform(0, every)
    while t < SECONDS:
        times.append(t)
        t += every + rng.uniform(-jitter, jitter)
    return times


def smooth(x, seconds):
    """A circular moving average, to take the edges off an envelope."""
    k = max(1, int(seconds * RATE))
    spec = np.fft.rfft(x)
    f = np.fft.rfftfreq(len(x), 1 / RATE)
    spec *= np.sinc(f * k / RATE)
    return np.fft.irfft(spec, len(x))


def channel(rng, starts):
    n = RATE * SECONDS
    # The deep water: a brown rumble, breathing slowly with the swell.
    deep = shaped_noise(rng, n, band(25, 260, 1.0))
    # The wash: pink-ish noise in the middle, the body of a wave.
    wash = shaped_noise(rng, n, band(180, 2600, 0.5))
    # The bright part of the wash as it runs up and back, and the hiss of a breaking crest.
    spray = shaped_noise(rng, n, band(1800, 9000, 0.35))
    hiss = shaped_noise(rng, n, band(3500, 14000, 0.2))

    swell = wave_envelope(n, starts, rise=2.6, crest=0.5, wash=3.6, rng=rng)
    swell = smooth(swell, 0.25)
    # The rising part of each wave is darker; the bright spray comes in as it crests and runs back.
    bright = smooth(np.maximum(0, swell - np.roll(swell, -1)) * RATE, 0.6)
    bright /= bright.max() + 1e-9
    # Now and then a wave breaks: a white hiss on its crest, quick to come and slow to go.
    breakers = [s + 2.4 + rng.uniform(0, 0.6) for s in starts if rng.random() < 0.45]
    white = smooth(wave_envelope(n, breakers, rise=0.18, crest=0.15, wash=1.6, rng=rng), 0.05)

    t = np.arange(n) / RATE
    slow = 0.8 + 0.2 * np.sin(2 * np.pi * 3 * t / SECONDS + rng.uniform(0, 6))  # the whole sea heaving, three times a loop
    mix = (0.55 * deep * (0.55 + 0.45 * swell / swell.max()) * slow
           + 0.75 * wash * (0.12 + swell)
           + 0.35 * spray * (0.05 + 0.8 * bright + 0.3 * swell)
           + 0.28 * hiss * white)
    return mix


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--wav", action="store_true", help="write sea.wav and stop (no ffmpeg needed)")
    args = ap.parse_args()
    rng = np.random.default_rng(SEED)
    starts = wave_times(rng, every=7.2, jitter=1.8)
    # Each ear hears much the same sea, a little apart: the waves share their times, give or take, but not their noise.
    left = channel(rng, starts)
    right = channel(rng, [s + rng.uniform(-0.35, 0.35) for s in starts])
    common = 0.5 * (left + right)
    stereo = np.stack([0.65 * left + 0.35 * common, 0.65 * right + 0.35 * common], axis=1)
    # Loud like the other ambience loops (they sit near -27 dB mean, -8 dB peak).
    stereo *= 10 ** (-27 / 20) / np.sqrt(np.mean(stereo ** 2))
    peak = np.abs(stereo).max()
    if peak > 10 ** (-6 / 20):
        stereo *= 10 ** (-6 / 20) / peak
    pcm = (np.clip(stereo, -1, 1) * 32767).astype("<i2")

    wav = os.path.join(OUT, "sea.wav") if args.wav else os.path.join(tempfile.mkdtemp(), "sea.wav")
    with wave.open(wav, "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(pcm.tobytes())
    if args.wav:
        print("wrote", os.path.abspath(wav))
        return
    ogg = os.path.join(OUT, "sea.ogg")
    subprocess.run(["ffmpeg", "-y", "-hide_banner", "-loglevel", "error", "-i", wav, "-c:a", "libvorbis", "-q:a", "3", ogg], check=True)
    print("wrote", os.path.abspath(ogg), os.path.getsize(ogg), "bytes")


if __name__ == "__main__":
    sys.exit(main())
