# AudioToTextAnalyzer Studio 🚀

AudioToTextAnalyzer Studio is a high-performance, enterprise-grade, **100% secure and offline** desktop application built using WPF (.NET 10). It transcribes standard audio feeds (MP3, WAV, M4A, etc.) into clean text and generates accurate subtitles natively on your local processor CPU without relying on any external cloud internet APIs.

## Key Features ✨
- **Offline Linguistic Core:** Runs completely offline via native C++ Whisper bindings.
- **Advanced Language Dropdown:** Dedicated support for Hinglish (Mixed Mode Matrix), pure English, and Hindi (हिन्दी Core).
- **Subtle Visualizer Track:** Real-time canvas-drawn blue geometric waveform signature preview.
- **Industrial Multi-Format Exports:** One-click shortcuts to export data to **Subtitles (.SRT)**, Excel-safe CSV, and clean text files.
- **Modern Dark Interface:** Premium dark-studio theme layout with custom soft-hover buttons.
- **Accurately Scrollable Terminal:** Automatic vertical scrollbar integration for large audio streams.

---

## Technical Installation & Setup Guide ⚙️

### Prerequisites
- Windows 10 / 11 (64-bit)
- Visual Studio 2026 with the **.NET 10.0 SDK** workload profile installed.

### Complete Offline Package Restoration 📦
This repository features an integrated local repository routing strategy (`nuget.config`). All top-level dependencies and their deep transitive sub-packages are tracked directly within the `./LocalPackages` directory. 
- You can safely run a **Build > Rebuild Solution** inside an isolated, disconnected network environment. Visual Studio extracts packages locally without checking the internet.

### Dynamic Offline AI Voice Model Setup 🧠
Due to GitHub file size limits, the core AI weights are not pushed to Git. The application features an **Intelligent Auto-Detect Fallback Engine** that dynamically searches your directory for model configurations.

1. Open your web browser and head to the official repository:
   👉 [Hugging Face - Whisper.cpp Models](https://huggingface.co/ggerganov/whisper.cpp/tree/main)
2. Download your preferred model file. The default target is **`ggml-small-q5_1.bin`** (approx. 190 MB), but you can download any variant (e.g., `ggml-tiny.bin`, `ggml-base.bin`, `ggml-small.bin`).
3. Locate your project's local output directory folder:
   📂 `AudioToTextAnalyzer\bin\Debug\net10.0-windows7.0\`
4. Paste the downloaded `.bin` file directly into this folder (right beside the main application executable). 
   * **Note:** Thanks to the auto-detect fallback feature, you do **not** need to manually rename the file. The engine automatically boots up any valid `ggml-*.bin` model file found in this folder.

---

## How to Run the Project 🏁
1. **Clone or Download** this repository onto your machine.
2. Place your downloaded Whisper `.bin` model file inside the output directory folder as instructed above.
3. Open the `.sln` file using **Visual Studio 2026**.
4. Go to the top menu and select **Build > Rebuild Solution**.
5. Press **F5** to run, sync local dependencies, and launch your secure offline workstation!

## Built With 🛠️
- **WPF & C# (.NET 10)** - Desktop User Interface Core Framework.
- **Whisper.net** - Offline multi-threaded OpenAI Speech Recognition wrapper.
- **NAudio** - Local wave format extraction, sampling, and resampling.
