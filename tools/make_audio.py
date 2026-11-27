"""Build Meilin's Japanese voice clips and small synthesized sound effects."""
import argparse
import json
import math
import wave
from pathlib import Path

import numpy as np
from kokoro_onnx import Kokoro
from misaki import ja


ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "assets" / "audio"
RATE = 24000
VOICE = "jf_alpha"


def write_wav(path, samples):
    pcm = np.rint(np.clip(samples, -1, 1) * 32767).astype("<i2")
    with wave.open(str(path), "wb") as result:
        result.setnchannels(1)
        result.setsampwidth(2)
        result.setframerate(RATE)
        result.writeframes(pcm.tobytes())


def note(frequency, duration, intensity):
    t = np.arange(round(RATE * duration), dtype=np.float64) / RATE
    envelope = np.minimum(1, t/.012) * np.exp(-t*7.0)
    return intensity * envelope * (np.sin(2*math.pi*frequency*t) +
                                    .22*np.sin(2*math.pi*frequency*2.01*t))


def chime(notes):
    duration = max(start+length for _, start, length, _ in notes) + .02
    samples = np.zeros(round(RATE * duration), dtype=np.float64)
    for frequency, start, length, intensity in notes:
        sound = note(frequency, length, intensity)
        offset = round(start * RATE)
        samples[offset:offset+len(sound)] += sound
    return samples


def make_effects():
    effects = {
        "hello": [(880,0,.25,.07), (1174,.11,.3,.055)],
        "love": [(1047,0,.28,.06), (1397,.12,.36,.055), (1760,.22,.28,.035)],
        "dance": [(784,0,.22,.065), (988,.10,.22,.065), (1174,.20,.32,.06)],
        "lift": [(660,0,.18,.07), (990,.08,.30,.06)],
        "land": [(784,0,.16,.055), (1047,.09,.25,.05)],
        "sleep": [(659,0,.3,.045), (523,.19,.40,.038)],
        "wake": [(659,0,.24,.05), (880,.12,.32,.055)],
        "walk": [(660,0,.10,.04), (880,.17,.12,.04)],
        "idle": [(1174,0,.24,.04), (1568,.16,.33,.03)],
        "idle_long": [(784,0,.22,.035), (659,.15,.32,.03)]
    }
    for event, notes in effects.items():
        write_wav(ASSETS / ("sfx-" + event + ".wav"), chime(notes))


def make_voices(lines, model_dir):
    g2p = ja.JAG2P()
    engine = Kokoro(str(model_dir / "kokoro-v1.0.onnx"),
                    str(model_dir / "voices-v1.0.bin"),
                    vocab_config=str(model_dir / "config.json"))
    for event, phrases in lines.items():
        for number, text in enumerate(phrases, 1):
            phonemes, _ = g2p(text)
            samples, sample_rate = engine.create(phonemes, voice=VOICE, speed=1.03, is_phonemes=True)
            if sample_rate != RATE or len(samples) < RATE // 10:
                raise RuntimeError("Invalid synthesized audio for " + event)
            peak = np.max(np.abs(samples))
            if peak < 0.001:
                raise RuntimeError("Silent synthesized audio for " + event)
            samples = samples * (0.49 / peak)
            write_wav(ASSETS / ("voice-%s-%d.wav" % (event, number)), samples)
            print("voice", event, number, flush=True)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--model-dir", type=Path, default=ROOT.parent / "kokoro-model")
    args = parser.parse_args()
    ASSETS.mkdir(parents=True, exist_ok=True)
    lines = json.loads((ROOT / "art" / "voice-lines.json").read_text(encoding="utf-8"))
    make_effects()
    make_voices(lines, args.model_dir)
    print("built", len(list(ASSETS.glob("voice-*.wav"))), "voices and",
          len(list(ASSETS.glob("sfx-*.wav"))), "effects")


if __name__ == "__main__":
    main()
