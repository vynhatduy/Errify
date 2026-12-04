import fs from "node:fs";
import path from "node:path";
import { createRequire } from "node:module";
import { fileURLToPath } from "node:url";

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);
const repoRoot = path.resolve(__dirname, "..");

const toolsNodeModules = path.join(repoRoot, "artifacts", ".tts-tools", "node_modules");
if (!fs.existsSync(toolsNodeModules)) {
  console.error(
    `Missing TTS dependencies at ${toolsNodeModules}. Run:\n  npm --prefix artifacts/.tts-tools install --no-save msedge-tts jszip`
  );
  process.exit(1);
}

const require = createRequire(import.meta.url);
const { MsEdgeTTS, OUTPUT_FORMAT } = require(path.join(toolsNodeModules, "msedge-tts"));
const JSZip = require(path.join(toolsNodeModules, "jszip"));

const samplesPath = path.join(__dirname, "dictation-100-samples.json");
const outputDir = path.join(repoRoot, "artifacts", "dictation-packs");
const outputZipPath = path.join(outputDir, "errify-dictation-100-samples.zip");

function streamToBuffer(stream) {
  return new Promise((resolve, reject) => {
    const chunks = [];
    stream.on("data", (chunk) => chunks.push(Buffer.isBuffer(chunk) ? chunk : Buffer.from(chunk)));
    stream.on("end", () => resolve(Buffer.concat(chunks)));
    stream.on("error", reject);
  });
}

async function synthesizeWithRetry(voice, text, maxAttempts = 4) {
  let lastError;
  for (let attempt = 1; attempt <= maxAttempts; attempt++) {
    const tts = new MsEdgeTTS({ connectionTimeoutMs: 15000, synthesisTimeoutMs: 30000 });
    try {
      await tts.setMetadata(voice, OUTPUT_FORMAT.AUDIO_24KHZ_48KBITRATE_MONO_MP3);
      const { audioStream } = tts.toStream(text);
      const buffer = await streamToBuffer(audioStream);
      if (!buffer || buffer.length < 512) {
        throw new Error(`Audio buffer too small (${buffer?.length ?? 0} bytes)`);
      }
      tts.close();
      return buffer;
    } catch (err) {
      lastError = err;
      try {
        tts.close();
      } catch {
        // ignore close error
      }
      if (attempt < maxAttempts) {
        await new Promise((r) => setTimeout(r, 700 * attempt));
      }
    }
  }
  throw new Error(`TTS failed for voice ${voice} after ${maxAttempts} attempts: ${lastError?.message ?? lastError}`);
}

async function main() {
  const samples = JSON.parse(fs.readFileSync(samplesPath, "utf8"));
  if (!Array.isArray(samples) || samples.length !== 100) {
    throw new Error(`Expected 100 samples in ${samplesPath}, found ${samples?.length ?? 0}`);
  }

  const maleCount = samples.filter((s) => s.gender === "male").length;
  const femaleCount = samples.filter((s) => s.gender === "female").length;
  console.log(`Loaded ${samples.length} samples (${maleCount} male, ${femaleCount} female).`);

  const zip = new JSZip();
  const manifestItems = [];
  const audioBuffers = new Array(samples.length);

  // Process in small batches to avoid opening too many simultaneous WebSockets
  const concurrency = 4;
  let nextIndex = 0;
  let completed = 0;

  async function worker() {
    while (true) {
      const idx = nextIndex++;
      if (idx >= samples.length) break;
      const sample = samples[idx];
      const buffer = await synthesizeWithRetry(sample.voice, sample.answerText);
      audioBuffers[idx] = buffer;
      completed++;
      if (completed % 10 === 0 || completed === samples.length) {
        console.log(`Synthesized ${completed}/${samples.length}...`);
      }
    }
  }

  await Promise.all(Array.from({ length: concurrency }, () => worker()));

  for (let i = 0; i < samples.length; i++) {
    const sample = samples[i];
    const padded = String(sample.order).padStart(3, "0");
    const audioFile = `audio/${padded}.mp3`;
    zip.file(audioFile, audioBuffers[i]);

    manifestItems.push({
      order: sample.order,
      title: sample.title,
      audioFile,
      answerText: sample.answerText
    });
  }

  const manifest = {
    title: "Errify Dictation 100 Samples (Male & Female Voices)",
    contentLevel: "B1",
    items: manifestItems
  };

  zip.file("manifest.json", JSON.stringify(manifest, null, 2));
  zip.file(
    "README.txt",
    [
      "ERRIFY DICTATION PACK - 100 SAMPLES (MALE & FEMALE VOICES)",
      "===========================================================",
      `Total items : ${samples.length}`,
      `Male voices : ${maleCount} (en-US-GuyNeural, en-US-AndrewNeural, en-US-BrianNeural, en-GB-RyanNeural)`,
      `Female voices: ${femaleCount} (en-US-JennyNeural, en-US-AriaNeural, en-US-AvaNeural, en-GB-SoniaNeural)`,
      "Format      : MP3 (24kHz, 48kbps, mono)",
      "Compatible  : Errify ZipDictationPackParser (manifest.json + audio/001..100.mp3)"
    ].join("\r\n") + "\r\n"
  );

  fs.mkdirSync(outputDir, { recursive: true });
  const zipBuffer = await zip.generateAsync({
    type: "nodebuffer",
    compression: "DEFLATE",
    compressionOptions: { level: 6 }
  });

  fs.writeFileSync(outputZipPath, zipBuffer);
  const sizeMb = (zipBuffer.length / (1024 * 1024)).toFixed(2);
  console.log(`Generated ${outputZipPath} (${sizeMb} MB, ${zipBuffer.length} bytes).`);
}

main().catch((err) => {
  console.error(err);
  process.exit(1);
});
