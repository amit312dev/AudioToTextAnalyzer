# AudioToTextAnalyzer Studio 🚀

AudioToTextAnalyzer Studio is a high-performance, enterprise-grade, **100% secure and offline** desktop application built using WPF (.NET 8). It transcribes standard audio feeds (MP3, WAV, M4A, etc.) into clean text and generates accurate subtitles natively on your local processor CPU without using any cloud internet APIs.

## Key Features ✨
- **Offline Linguistic Core:** Runs completely offline via native C++ Whisper bindings.
- **Advanced Language Dropdown:** Dedicated support for Hinglish (Mixed Mode Matrix), pure English, and Hindi.
- **Subtle Visualizer Track:** Real-time canvas-drawn blue geometric waveform signature preview.
- **Industrial Multi-Format Exports:** One-click shortcuts to export data to **Subtitles (.SRT)**, Excel-safe CSV, and clean text files.
- **Modern Dark Interface:** Premium dark-studio theme layout with custom soft-hover buttons.
- **Accurately Scrollable Terminal:** Automatic vertical scrollbar integration for large audio streams.

---

## Technical Installation & Setup Guide ⚙️

### Prerequisites
- Windows 10 / 11 (64-bit)
- Visual Studio 2022 with **.NET 8.0 SDK** workload installed.

### Crucial Step: Downloading the Offline AI Voice Model 🧠
Because this application runs completely offline, the core AI weights are not pushed to Git due to large file constraints. You **MUST** download and place the model manually before launching the application:

1. Open your web browser and navigate to the official Hugging Face hub: 
   👉 [Hugging Face - Whisper.cpp Repository](https://huggingface.co)
2. The download for **`ggml-small-q5_1.bin`** (approx. 190 mb) will trigger automatically.
3. Direct Link to download : https://huggingface.co/ggerganov/whisper.cpp/tree/main
4. Locate your project's local output destination directory:
   `AudioToTextAnalyzer\bin\x64\Debug\net8.0-windows\`
5. Copy and paste the downloaded `ggml-small-q5_1.bin` file straight into this exact folder (right beside the main `AudioToTextAnalyzer.exe` executable file).

---

## How to Run the Project 🏁
1. Clone this repository locally.
2. Ensure the `.bin` model file is positioned inside the build output folder as directed above.
3. Open the `.sln` file in Visual Studio.
4. Set your build configuration architecture compilation target from **Any CPU** to **x64**.
5. Press **F5** to compile, sync dependencies, and launch the dashboard interface successfully!

## Built With 🛠️
- **WPF & C# (.NET 8)** - Desktop User Interface Core Framework.
- **Whisper.net** - Offline multi-threaded OpenAI Speech Recognition wrapper.
- **NAudio** - Local wave format extraction, sampling, and resampling.
