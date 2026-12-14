"""按 BGM 的 50% 响度重制 Assets/Materials/SFX 下的音效片段。

基准：BGM（MonkeysSpinningMonkeys.ogg）实测 -20.0 LUFS。
普通音效均衡到 -26.0 LUFS（BGM 的 50%），爆炸与岩石碎裂提升到 -18.0 LUFS，比其余音效高 8 dB。
响度差主要来自峰值因数，抬升前先做前馈压缩把瞬态收进控制范围，再由逐样本限幅压到 -1.5 dBFS。
源文件取自 Tools/AudioTools/backup/ 的原始备份，处理结果覆盖资产，可重复执行。
"""

import shutil
import subprocess
import wave
from pathlib import Path

import numpy as np

FF = r"C:\Users\12248\.dsh-wallpaper-engine\ffmpeg\ffmpeg.exe"
ROOT = Path(r"D:\Unity\Projects\My_3DProject")
SFX_DIR = ROOT / "Assets" / "Materials" / "SFX"
WORK_DIR = ROOT / "Tools" / "AudioTools"
TEMP_DIR = WORK_DIR / "temp"
BACKUP_DIR = WORK_DIR / "backup"

NORMAL_LUFS = -26.0       # BGM 的 50%
IMPACT_LUFS = -18.0       # 爆炸与破碎
IMPACT_FILES = {"Explosion.wav", "岩石碎裂.wav"}
PEAK_LIMIT_DB = -1.5
SR = 44100


def decode(source, destination):
    subprocess.run([FF, "-y", "-v", "error", "-i", str(source), "-ar", str(SR),
                    "-c:a", "pcm_s16le", str(destination)], check=True)


def read_wav(path):
    with wave.open(str(path), "rb") as handle:
        channels = handle.getnchannels()
        data = np.frombuffer(handle.readframes(handle.getnframes()), dtype="<i2").astype(np.float64) / 32768.0
    return data.reshape(-1, channels)


def write_wav(path, samples):
    payload = np.clip(np.round(samples * 32767.0), -32768, 32767).astype("<i2")
    with wave.open(str(path), "wb") as handle:
        handle.setnchannels(samples.shape[1])
        handle.setsampwidth(2)
        handle.setframerate(SR)
        handle.writeframes(payload.tobytes())


def measure_lufs(path):
    result = subprocess.run(
        [FF, "-hide_banner", "-nostats", "-i", str(path), "-filter_complex", "ebur128", "-f", "null", "-"],
        capture_output=True, text=True, encoding="utf-8", errors="ignore")
    lines = [line for line in result.stderr.splitlines() if "I:" in line and "LUFS" in line]
    return float(lines[-1].split("I:")[1].split("LUFS")[0].strip()) if lines else None


def peak_db(samples):
    return 20 * np.log10(max(np.abs(samples).max(), 1e-9))


def compress(samples, threshold_db=-25.0, ratio=5.0, attack_ms=3.0, release_ms=120.0):
    """前馈压缩：一条包络增益作用到所有声道，用于收低爆炸与破碎的峰值因数。"""
    envelope = np.abs(samples).max(axis=1)
    attack = np.exp(-1.0 / (SR * attack_ms / 1000.0))
    release = np.exp(-1.0 / (SR * release_ms / 1000.0))

    smoothed = np.empty_like(envelope)
    level = 0.0
    for index, value in enumerate(envelope):
        coefficient = attack if value > level else release
        level = coefficient * level + (1.0 - coefficient) * value
        smoothed[index] = level

    level_db = 20 * np.log10(np.maximum(smoothed, 1e-9))
    over = level_db - threshold_db
    reduction = np.where(over > 0.0, over * (1.0 - 1.0 / ratio), 0.0)
    return samples * (10 ** (-reduction / 20.0))[:, None]


def limit(samples, ceiling_db=PEAK_LIMIT_DB, attack_ms=1.0, release_ms=60.0):
    """逐样本限幅：只在超过上限的位置压增益，避免整段缩放把响度拉回去。"""
    ceiling = 10 ** (ceiling_db / 20.0)
    target_gain = np.minimum(1.0, ceiling / np.maximum(np.abs(samples).max(axis=1), 1e-9))
    attack = np.exp(-1.0 / (SR * attack_ms / 1000.0))
    release = np.exp(-1.0 / (SR * release_ms / 1000.0))

    smoothed = np.empty_like(target_gain)
    level = 1.0
    for index, value in enumerate(target_gain):
        coefficient = attack if value < level else release
        level = coefficient * level + (1.0 - coefficient) * value
        smoothed[index] = min(level, value)
    return samples * smoothed[:, None]


def normalize(source, target_lufs, use_compression):
    decoded = TEMP_DIR / "decoded.wav"
    decode(source, decoded)
    samples = read_wav(decoded)
    if use_compression:
        samples = compress(samples)

    gain_db = target_lufs - (measure_lufs(decoded) or target_lufs)
    result = samples
    for _ in range(5):
        result = limit(samples * 10 ** (gain_db / 20.0))
        write_wav(TEMP_DIR / "processed.wav", result)
        current = measure_lufs(TEMP_DIR / "processed.wav")
        if current is None:
            break
        delta = target_lufs - current
        if abs(delta) < 0.4:
            break
        gain_db += delta

    return peak_db(result)


def encode(source, destination):
    codec = ["-c:a", "libmp3lame", "-b:a", "192k"] if destination.suffix.lower() == ".mp3" else ["-c:a", "pcm_s16le"]
    subprocess.run([FF, "-y", "-v", "error", "-i", str(source), *codec, str(destination)], check=True)


def main():
    TEMP_DIR.mkdir(parents=True, exist_ok=True)
    rows = []
    for source in sorted(SFX_DIR.iterdir()):
        if source.suffix.lower() not in (".mp3", ".wav"):
            continue

        backup = BACKUP_DIR / source.name
        if not backup.exists():
            shutil.copy2(source, backup)

        is_impact = source.name in IMPACT_FILES
        target = IMPACT_LUFS if is_impact else NORMAL_LUFS

        decode(backup, TEMP_DIR / "origin.wav")
        origin_lufs = measure_lufs(TEMP_DIR / "origin.wav")
        peak = normalize(backup, target, use_compression=is_impact)
        encode(TEMP_DIR / "processed.wav", source)
        new_lufs = measure_lufs(TEMP_DIR / "processed.wav")
        rows.append((source.name, origin_lufs, new_lufs, peak, target))

    print(f"{'文件':<16}{'原LUFS':>9}{'新LUFS':>9}{'新峰值':>9}{'目标':>8}")
    for name, before, after, peak, target in rows:
        print(f"{name:<16}{before:>9.1f}{after:>9.1f}{peak:>9.1f}{target:>8.1f}")


if __name__ == "__main__":
    main()
