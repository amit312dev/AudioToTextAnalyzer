using Microsoft.VisualBasic;
using Microsoft.Win32;
using NAudio.Wave;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Whisper.net;

namespace AudioToTextAnalyzer
{
    public partial class MainWindow : Window
    {
        private string selectedFilePath = string.Empty;
        private readonly string modelPath = "ggml-small-q5_1.bin";
        private readonly List<WhisperSegmentData> transcribedSegments = new List<WhisperSegmentData>();
        private DispatcherTimer? mediaTimer;

        public MainWindow()
        {
            InitializeComponent();
            InitializeMediaTimer();
        }

        // Initialize background UI polling loop to track playback progression
        private void InitializeMediaTimer()
        {
            mediaTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(500)
            };
            mediaTimer.Tick += MediaTimer_Tick;
        }

        // Handle native Windows file selection filtering boundaries
        private void OnBrowseFileClick(object sender, RoutedEventArgs e)
        {
            var openFileDialog = new OpenFileDialog
            {
                Filter = "Audio Files|*.mp3;*.wav;*.m4a;*.mp4;*.wma;*.ogg;*.flac",
                Title = "Select Audio File"
            };

            if (openFileDialog.ShowDialog() == true)
            {
                selectedFilePath = openFileDialog.FileName;
                TxtFilePath.Text = selectedFilePath;

                // Disable player buttons for a split second to reset state securely
                BtnPlay.IsEnabled = false;
                BtnPause.IsEnabled = false;
                BtnStop.IsEnabled = false;
                TxtMediaTimer.Text = "00:00 / 00:00";

                // Mount the file directly to the media player layout
                LocalAudioPlayer.Source = new Uri(selectedFilePath);

                // Crucial: Tell the engine to load the file in background so it reads the duration instantly
                LocalAudioPlayer.Play();
                LocalAudioPlayer.Pause();

                TxtStatus.Text = "System Status: New file source mounted.";

                try
                {
                    // NEW: Automatically generate waveform visualization right after browsing without conversion
                    string uniqueId = Guid.NewGuid().ToString("N");
                    string tempWavPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"temp_wave_preview_{uniqueId}.wav");

                    ConvertAudioToWhisperFormat(selectedFilePath, tempWavPath);
                    RenderStaticWaveformVisualizer(tempWavPath);

                    if (System.IO.File.Exists(tempWavPath)) System.IO.File.Delete(tempWavPath);
                }
                catch { /* Safely ignore background rendering glitches if any */ }
            }
        }

        // Execution management logic for standard pipeline transcription
        private async void OnConvertClick(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(selectedFilePath) || !System.IO.File.Exists(selectedFilePath))
            {
                MessageBox.Show("Please select a valid audio file first.", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            BtnConvert.IsEnabled = false;
            ProgressIndicatorArea.Visibility = Visibility.Visible;
            EngineProgressBar.Value = 0;
            TxtProgressStatus.Text = "Standardizing waveforms...";
            TxtProgressPercentage.Text = "0%";
            transcribedSegments.Clear();

            // FIX: Generate a completely UNIQUE temporary filename using a random GUID
            // This strictly ensures that consecutive conversions NEVER conflict or lock each other
            string uniqueId = Guid.NewGuid().ToString("N");
            string tempWavPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"temp_whisper_{uniqueId}.wav");

            try
            {
                // Explicitly isolate the media element source to break any hidden UI media player locks
                StopAudioPlayback();
                LocalAudioPlayer.Source = null;

                // Step 1: Transcode input format asynchronously inside an isolated task thread
                await Task.Run(() => ConvertAudioToWhisperFormat(selectedFilePath, tempWavPath));
                RenderStaticWaveformVisualizer(tempWavPath);

                EngineProgressBar.Value = 20;
                TxtProgressPercentage.Text = "20%";
                TxtProgressStatus.Text = "Loading offline models...";

                // Step 2: Execute heavy AI linguistic array decoding pipelines
                string finalResultText = await Task.Run(async () => await ProcessAudioWithSubtitlesAsync(tempWavPath));

                TxtResult.Text = finalResultText;

                // Complete the visual cycle instantly
                EngineProgressBar.Value = 100;
                TxtProgressPercentage.Text = "100%";
                TxtProgressStatus.Text = "Completed.";
                TxtStatus.Text = "System Status: Core process finalized successfully.";
            }
            catch (Exception ex)
            {
                TxtResult.Text = $"Exception: {ex.Message}";
                TxtStatus.Text = "System Status: Process exception thrown.";
            }
            finally
            {
                // Safe Cleanup Block: Unlink and sweep the uniquely allocated working file safely from memory disk
                if (System.IO.File.Exists(tempWavPath))
                {
                    try { System.IO.File.Delete(tempWavPath); } catch { }
                }

                // Re-enable interface anchors and remount source properties cleanly
                BtnConvert.IsEnabled = true;
                if (!string.IsNullOrEmpty(selectedFilePath) && System.IO.File.Exists(selectedFilePath))
                {
                    LocalAudioPlayer.Source = new Uri(selectedFilePath);
                }
            }
        }

        // Transform varying input compression formats to 16kHz Mono PCM WAV wrappers
        private void ConvertAudioToWhisperFormat(string inputPath, string outputPath)
        {
            // Explicit blocks ensure files are fully closed immediately after creation
            using (var reader = new AudioFileReader(inputPath))
            {
                var targetFormat = new WaveFormat(16000, 16, 1);
                using (var resampler = new MediaFoundationResampler(reader, targetFormat))
                {
                    resampler.ResamplerQuality = 60;
                    WaveFileWriter.CreateWaveFile(outputPath, resampler);
                }
            } // Files are 100% unlocked here
        }

        // Stream and read target structures natively without network access layers
        private async Task<string> ProcessAudioWithSubtitlesAsync(string wavPath)
        {
            if (!System.IO.File.Exists(modelPath))
            {
                throw new FileNotFoundException($"Model file '{modelPath}' missing from executable bin folder.");
            }

            using var whisperFactory = WhisperFactory.FromPath(modelPath);
            var builder = whisperFactory.CreateBuilder();

            int selectedIndex = 0;
            Dispatcher.Invoke(() => selectedIndex = ComboLanguage.SelectedIndex);

            switch (selectedIndex)
            {
                case 0: builder.WithLanguage("auto"); break;
                case 1: builder.WithLanguage("en").WithPrompt("Accha suno, is audio ko Hinglish me text convert karo."); break;
                case 2: builder.WithLanguage("en"); break;
                case 3: builder.WithLanguage("hi"); break;
            }

            // HIGH-SPEED OPTIMIZATION 1: Enforce hardware multi-threading to use all available CPU cores.
            // This will drastically reduce processing time for 10-minute large audio files.
            int cpuThreads = Environment.ProcessorCount;
            if (cpuThreads > 1)
            {
                // Keep 1 thread free for OS stability, use the rest for blazing-fast local AI math computing
                builder.WithThreads(cpuThreads - 1);
            }
            else
            {
                builder.WithThreads(1);
            }

            // HIGH-SPEED OPTIMIZATION 2: Configure Whisper parameters for faster local inference
            builder.WithGreedySamplingStrategy(); // Fastest standard token scanning matrix

            using var processor = builder.Build();
            using var fileStream = System.IO.File.OpenRead(wavPath);
            var sb = new StringBuilder();
            long totalBytes = fileStream.Length;

            // We track percentage to prevent spamming the UI framework thread excessively
            int lastReportedPercentage = 0;

            await foreach (var segment in processor.ProcessAsync(fileStream))
            {
                sb.Append(segment.Text + " ");
                transcribedSegments.Add(new WhisperSegmentData { Start = segment.Start, End = segment.End, Text = segment.Text.Trim() });

                // Calculate progress dynamically
                double progressRatio = (double)fileStream.Position / totalBytes;
                int mappedPercentage = 20 + (int)(progressRatio * 75);
                if (mappedPercentage > 95) mappedPercentage = 95;

                // HIGH-SPEED OPTIMIZATION 3: Only update the UI when the percentage actually changes.
                // This stops the UI framework from lagging during heavy 10-minute array background calculations.
                if (mappedPercentage > lastReportedPercentage)
                {
                    lastReportedPercentage = mappedPercentage;
                    Dispatcher.Invoke(() =>
                    {
                        EngineProgressBar.Value = mappedPercentage;
                        TxtProgressStatus.Text = "Accelerated offline decoding running...";
                        TxtProgressPercentage.Text = $"{mappedPercentage}%";
                    });
                }
            }

            return sb.ToString().Trim();
        }

        // Handle layout and cache purging
        private void OnClearClick(object sender, RoutedEventArgs e)
        {
            var result = MessageBox.Show("Are you sure you want to clear everything?", "Confirm Reset", MessageBoxButton.YesNo, MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                // 1. Clear transcription text box and memory caches
                TxtResult.Clear();
                transcribedSegments.Clear();

                // 2. Clear the browsed file path and reset the textbox string
                selectedFilePath = string.Empty;
                TxtFilePath.Text = "Mount an external track channel to begin...";

                // 3. Clear geometric waveform visualization
                WaveformCanvas.Children.Clear();

                // 4. Forcefully reset progress bar values and completely hide the area
                EngineProgressBar.Value = 0;
                TxtProgressPercentage.Text = "0%";
                TxtProgressStatus.Text = "Ready for next conversion...";
                ProgressIndicatorArea.Visibility = Visibility.Collapsed;

                // 5. Reset audio playback states safely and detach the loaded media source
                StopAudioPlayback();
                LocalAudioPlayer.Source = null;
                BtnPlay.IsEnabled = false;

                // 6. FIX: Forcefully reset the media timer text back to zero values
                TxtMediaTimer.Text = "00:00 / 00:00";

                // 7. Ensure the Convert button is explicitly re-enabled for the next use
                BtnConvert.IsEnabled = true;

                TxtStatus.Text = "System Status: Entire session has been reset. Ready for new file.";
            }
        }

        // Fast estimation wave renderer loop
        private void RenderStaticWaveformVisualizer(string wavPath)
        {
            WaveformCanvas.Children.Clear();
            double width = WaveformCanvas.ActualWidth;
            double height = WaveformCanvas.ActualHeight;
            if (width <= 0 || height <= 0) return;

            using var reader = new AudioFileReader(wavPath);
            long totalSamples = reader.Length / (reader.WaveFormat.BitsPerSample / 8);
            int sampleStep = (int)(totalSamples / width);
            if (sampleStep < 1) sampleStep = 1;

            var buffer = new float[sampleStep];
            int x = 0;
            while (reader.Read(buffer, 0, sampleStep) > 0 && x < width)
            {
                float max = 0;
                foreach (var sample in buffer) if (Math.Abs(sample) > max) max = Math.Abs(sample);
                double lineHeight = max * height;

                // FIX: Added System.Windows.Shapes. explicitly before Line to solve both conflicts
                var line = new System.Windows.Shapes.Line
                {
                    X1 = x,
                    Y1 = (height - lineHeight) / 2,
                    X2 = x,
                    Y2 = (height + lineHeight) / 2,
                    Stroke = new SolidColorBrush(Color.FromRgb(37, 99, 235)),
                    StrokeThickness = 1.5
                };
                WaveformCanvas.Children.Add(line);
                x++;
            }
        }

        private void WaveformCanvas_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (!string.IsNullOrEmpty(selectedFilePath) && ProgressIndicatorArea.Visibility == Visibility.Visible)
            {
                string tempWavPath = Path.Combine(Path.GetTempPath(), "temp_whisper_input.wav");
                if (File.Exists(tempWavPath)) RenderStaticWaveformVisualizer(tempWavPath);
            }
        }

        #region Exports Base
        private void OnCopyClick(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(TxtResult.Text)) Clipboard.SetText(TxtResult.Text);
        }

        private void OnExportTxtClick(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(TxtResult.Text)) return;
            var sfd = new SaveFileDialog { Filter = "Text Files (*.txt)|*.txt", FileName = "Transcript.txt" };
            if (sfd.ShowDialog() == true) File.WriteAllText(sfd.FileName, TxtResult.Text, Encoding.UTF8);
        }

        private void OnExportCsvClick(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(TxtResult.Text)) return;
            var sfd = new SaveFileDialog { Filter = "CSV Files (*.csv)|*.csv", FileName = "TranscriptData.csv" };
            if (sfd.ShowDialog() == true)
            {
                var csv = new StringBuilder();
                csv.AppendLine("Timestamp,Content");
                string escaped = TxtResult.Text.Replace("\"", "\"\"");
                csv.AppendLine($"\"{DateTime.Now:yyyy-MM-dd HH:mm:ss}\",\"{escaped}\"");
                File.WriteAllText(sfd.FileName, csv.ToString(), Encoding.UTF8);
            }
        }

        private void OnExportSrtClick(object sender, RoutedEventArgs e)
        {
            if (transcribedSegments.Count == 0) return;
            var sfd = new SaveFileDialog { Filter = "Subtitles (*.srt)|*.srt", FileName = "Subtitles.srt" };
            if (sfd.ShowDialog() == true)
            {
                var srt = new StringBuilder();
                for (int i = 0; i < transcribedSegments.Count; i++)
                {
                    var seg = transcribedSegments[i];
                    srt.AppendLine((i + 1).ToString());
                    srt.AppendLine($"{seg.Start:hh\\:mm\\:ss\\,fff} --> {seg.End:hh\\:mm\\:ss\\,fff}");
                    srt.AppendLine(seg.Text);
                    srt.AppendLine();
                }
                File.WriteAllText(sfd.FileName, srt.ToString(), Encoding.UTF8);
            }
        }

        // Shortcut definitions handling modifiers
        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Space && !TxtResult.IsFocused)
            {
                e.Handled = true;
                if (BtnPlay.IsEnabled && !BtnPause.IsEnabled) OnPlayClick(this, new RoutedEventArgs());
                else if (!BtnPlay.IsEnabled && BtnPause.IsEnabled) OnPauseClick(this, new RoutedEventArgs());
            }

            if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control && e.Key == Key.S)
            {
                e.Handled = true;
                OnExportSrtClick(this, new RoutedEventArgs());
            }
        }
        #endregion

        #region Audio Media Control Core
        private void OnPlayClick(object sender, RoutedEventArgs e)
        {
            LocalAudioPlayer.Play();
            mediaTimer?.Start();
            BtnPlay.IsEnabled = false;
            BtnPause.IsEnabled = true;
            BtnStop.IsEnabled = true;
        }

        private void OnPauseClick(object sender, RoutedEventArgs e)
        {
            LocalAudioPlayer.Pause();
            mediaTimer?.Stop();
            BtnPlay.IsEnabled = true;
            BtnPause.IsEnabled = false;
        }

        private void OnStopClick(object sender, RoutedEventArgs e)
        {
            StopAudioPlayback();
        }

        private void StopAudioPlayback()
        {
            LocalAudioPlayer.Stop();
            mediaTimer?.Stop();
            BtnPlay.IsEnabled = true;
            BtnPause.IsEnabled = false;
            BtnStop.IsEnabled = false;
            if (LocalAudioPlayer.NaturalDuration.HasTimeSpan)
                TxtMediaTimer.Text = $"00:00 / {FormatTime(LocalAudioPlayer.NaturalDuration.TimeSpan)}";
        }

        private void LocalAudioPlayer_MediaOpened(object sender, RoutedEventArgs e)
        {
            // FIX: This event fires exactly when windows safely loads the file headers into memory
            if (LocalAudioPlayer.NaturalDuration.HasTimeSpan)
            {
                // Display the correct total duration instantly after browsing
                TxtMediaTimer.Text = $"00:00 / {FormatTime(LocalAudioPlayer.NaturalDuration.TimeSpan)}";

                // Enable media player controls immediately so user can listen without converting
                BtnPlay.IsEnabled = true;
                BtnPause.IsEnabled = false;
                BtnStop.IsEnabled = false;

                TxtStatus.Text = "System Status: Media timeline loaded successfully.";
            }
        }

        private void LocalAudioPlayer_MediaEnded(object sender, RoutedEventArgs e)
        {
            StopAudioPlayback();
        }

        private void MediaTimer_Tick(object? sender, EventArgs e)
        {
            if (LocalAudioPlayer.NaturalDuration.HasTimeSpan)
                TxtMediaTimer.Text = $"{FormatTime(LocalAudioPlayer.Position)} / {FormatTime(LocalAudioPlayer.NaturalDuration.TimeSpan)}";
        }

        private string FormatTime(TimeSpan ts) => $"{(int)ts.TotalMinutes:D2}:{ts.Seconds:D2}";
        #endregion
    }

    public class WhisperSegmentData
    {
        public TimeSpan Start { get; set; }
        public TimeSpan End { get; set; }
        public string Text { get; set; } = string.Empty;
    }
}