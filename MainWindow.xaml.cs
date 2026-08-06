using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using NAudio.Wave;
using Whisper.net;

namespace AudioToTextAnalyzer
{
    public partial class MainWindow : Window
    {
        private string selectedFilePath = string.Empty;
       // private readonly string modelPath = "ggml-small-q5_1.bin";
        private readonly List<WhisperSegmentData> transcribedSegments = new List<WhisperSegmentData>();
        private DispatcherTimer mediaTimer = null!;

        private string ModelPath
{
    get
    {
        // 1. Target the preferred optimal language model next to the active .exe context
        string preferredPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ggml-small-q5_1.bin");
        if (System.IO.File.Exists(preferredPath)) return preferredPath;

        // 2. FAILSAFE TRIGGER: Scan the local environment directories for any alternate 'ggml-*.bin' file
        string[] matchingFiles = System.IO.Directory.GetFiles(AppDomain.CurrentDomain.BaseDirectory, "ggml-*.bin");
        if (matchingFiles.Length > 0) return matchingFiles[0]; // Intercept execution crash and map the alternative model dynamically

        // 3. ABSOLUTE STANDBY: Default back to the core path string to let the pipeline handle structural exceptions gracefully
        return preferredPath;
    }
}

        public MainWindow()
        {
            InitializeComponent();
            InitializeMediaTimer();
        }

        private void InitializeMediaTimer()
        {
            mediaTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(500)
            };
            mediaTimer.Tick += MediaTimer_Tick;
        }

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

                // Mount source to local audio player immediately
                LocalAudioPlayer.Source = new Uri(selectedFilePath);
                BtnPlay.IsEnabled = true;
                TxtStatus.Text = "System Status: New file source mounted.";

                // Automatically display duration when file is browsed
                LocalAudioPlayer.Play();
                LocalAudioPlayer.Pause();
            }
        }

        private async void OnConvertClick(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(selectedFilePath) || !System.IO.File.Exists(selectedFilePath))
            {
                MessageBox.Show("Please select a valid audio file first.", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // Keep media player interactive, only disable conversion button to prevent duplicate clicks
            BtnConvert.IsEnabled = false;
            ProgressIndicatorArea.Visibility = Visibility.Visible;
            EngineProgressBar.Value = 0;
            TxtProgressStatus.Text = "Standardizing waveforms...";
            TxtProgressPercentage.Text = "0%";
            transcribedSegments.Clear();

            // Generate unique temp name to fully avoid Windows File Access/Lock errors
            string uniqueId = Guid.NewGuid().ToString("N");
            string tempWavPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"temp_whisper_{uniqueId}.wav");

            try
            {
                // Run file transcoding 100% on a background thread to keep UI completely alive
                await Task.Run(() => ConvertAudioToWhisperFormat(selectedFilePath, tempWavPath));

                // Draw static audio fingerprint layout
                RenderStaticWaveformVisualizer(tempWavPath);

                Dispatcher.Invoke(() =>
                {
                    EngineProgressBar.Value = 20;
                    TxtProgressPercentage.Text = "20%";
                    TxtProgressStatus.Text = "Loading hardware acceleration models...";
                });

                // Run heavy AI decoding strictly on a background task context
                string finalResultText = await Task.Run(async () => await ProcessAudioWithSubtitlesAsync(tempWavPath));

                // Instantly update terminal view area and snap progress metrics safely to 100%
                TxtResult.Text = finalResultText;
                EngineProgressBar.Value = 100;
                TxtProgressPercentage.Text = "100%";
                TxtProgressStatus.Text = "Completed.";
                TxtStatus.Text = "System Status: Core process finalized successfully.";
            }
            catch (Exception ex)
            {
                TxtResult.Text = $"Exception Error Encountered: {ex.Message}";
                TxtStatus.Text = "System Status: Process exception thrown.";
            }
            finally
            {
                BtnConvert.IsEnabled = true;

                // Safe Disk Purge: Cleanup temporary wave allocations without crashing
                if (System.IO.File.Exists(tempWavPath))
                {
                    try { System.IO.File.Delete(tempWavPath); } catch { }
                }
            }
        }

        private void ConvertAudioToWhisperFormat(string inputPath, string outputPath)
        {
            // Explicitly scope readers to release stream handles immediately after execution finishes
            using (var reader = new AudioFileReader(inputPath))
            {
                var targetFormat = new WaveFormat(16000, 16, 1);
                using (var resampler = new MediaFoundationResampler(reader, targetFormat))
                {
                    resampler.ResamplerQuality = 60;
                    WaveFileWriter.CreateWaveFile(outputPath, resampler);
                }
            }
        }

        private async Task<string> ProcessAudioWithSubtitlesAsync(string wavPath)
        {
            using var whisperFactory = WhisperFactory.FromPath(ModelPath);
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

            // Activate CPU multi-threading across all cores to boost parsing speeds
            int cpuThreads = Environment.ProcessorCount;
            builder.WithThreads(cpuThreads > 1 ? cpuThreads - 1 : 1);
            builder.WithGreedySamplingStrategy();

            using var processor = builder.Build();
            using var fileStream = System.IO.File.OpenRead(wavPath);
            var sb = new StringBuilder();
            long totalBytes = fileStream.Length;
            int lastReportedPercentage = 0;

            await foreach (var segment in processor.ProcessAsync(fileStream))
            {
                sb.Append(segment.Text + " ");
                transcribedSegments.Add(new WhisperSegmentData { Start = segment.Start, End = segment.End, Text = segment.Text.Trim() });

                double progressRatio = (double)fileStream.Position / totalBytes;
                int mappedPercentage = 20 + (int)(progressRatio * 75);
                if (mappedPercentage > 95) mappedPercentage = 95;

                // Only dispatch updates when numerical step changes to eliminate UI thread choking
                if (mappedPercentage > lastReportedPercentage)
                {
                    lastReportedPercentage = mappedPercentage;
                    Dispatcher.Invoke(() =>
                    {
                        EngineProgressBar.Value = mappedPercentage;
                        TxtProgressStatus.Text = "Accelerated multi-threaded decoding running...";
                        TxtProgressPercentage.Text = $"{mappedPercentage}%";
                    });
                }
            }

            return sb.ToString().Trim();
        }

        private void OnClearClick(object sender, RoutedEventArgs e)
        {
            var result = MessageBox.Show("Are you sure you want to clear everything?", "Confirm Reset", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (result == MessageBoxResult.Yes)
            {
                TxtResult.Clear();
                transcribedSegments.Clear();
                selectedFilePath = string.Empty;
                TxtFilePath.Text = "Mount an external track channel to begin...";
                WaveformCanvas.Children.Clear();

                EngineProgressBar.Value = 0;
                TxtProgressPercentage.Text = "0%";
                TxtProgressStatus.Text = "Ready for next conversion...";
                ProgressIndicatorArea.Visibility = Visibility.Collapsed;

                StopAudioPlayback();
                LocalAudioPlayer.Source = null;
                BtnPlay.IsEnabled = false;
                TxtMediaTimer.Text = "00:00 / 00:00";
                BtnConvert.IsEnabled = true;

                TxtStatus.Text = "System Status: Entire session has been reset.";
            }
        }

        private void RenderStaticWaveformVisualizer(string wavPath)
        {
            Dispatcher.Invoke(() => WaveformCanvas.Children.Clear());
            double width = 0; double height = 0;

            Dispatcher.Invoke(() => { width = WaveformCanvas.ActualWidth; height = WaveformCanvas.ActualHeight; });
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
                int activeX = x;
                Dispatcher.Invoke(() =>
                {
                    var line = new System.Windows.Shapes.Line
                    {
                        X1 = activeX,
                        Y1 = (height - lineHeight) / 2,
                        X2 = activeX,
                        Y2 = (height + lineHeight) / 2,
                        Stroke = new SolidColorBrush(Color.FromRgb(37, 99, 235)),
                        StrokeThickness = 1.5
                    };
                    WaveformCanvas.Children.Add(line);
                });
                x++;
            }
        }

        private void WaveformCanvas_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (!string.IsNullOrEmpty(selectedFilePath) && ProgressIndicatorArea.Visibility == Visibility.Visible)
            {
                string uniqueId = Guid.NewGuid().ToString("N");
                string tempWavPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"temp_whisper_{uniqueId}.wav");
                if (System.IO.File.Exists(tempWavPath)) RenderStaticWaveformVisualizer(tempWavPath);
            }
        }

        #region Operational Action Handlers
        private void OnCopyClick(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(TxtResult.Text)) Clipboard.SetText(TxtResult.Text);
        }

        private void OnExportTxtClick(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(TxtResult.Text)) return;
            var sfd = new SaveFileDialog { Filter = "Text Files (*.txt)|*.txt", FileName = "Transcript.txt" };
            if (sfd.ShowDialog() == true) System.IO.File.WriteAllText(sfd.FileName, TxtResult.Text, Encoding.UTF8);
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
                System.IO.File.WriteAllText(sfd.FileName, csv.ToString(), Encoding.UTF8);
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
                System.IO.File.WriteAllText(sfd.FileName, srt.ToString(), Encoding.UTF8);
            }
        }

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Space && !TxtResult.IsFocused)
            {
                e.Handled = true;
                if (BtnPlay.IsEnabled && (mediaTimer == null || !mediaTimer.IsEnabled)) OnPlayClick(this, new RoutedEventArgs());
                else if (mediaTimer != null && mediaTimer.IsEnabled) OnPauseClick(this, new RoutedEventArgs());
            }
            if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control && e.Key == Key.S)
            {
                e.Handled = true;
                OnExportSrtClick(this, new RoutedEventArgs());
            }
        }
        #endregion

        #region Media Player Context Synchronizers
        private void OnPlayClick(object sender, RoutedEventArgs e) { LocalAudioPlayer.Play(); mediaTimer?.Start(); BtnPlay.IsEnabled = false; BtnPause.IsEnabled = true; BtnStop.IsEnabled = true; }
        private void OnPauseClick(object sender, RoutedEventArgs e) { LocalAudioPlayer.Pause(); mediaTimer?.Stop(); BtnPlay.IsEnabled = true; BtnPause.IsEnabled = false; }
        private void OnStopClick(object sender, RoutedEventArgs e) { StopAudioPlayback(); }
        private void StopAudioPlayback() { LocalAudioPlayer.Stop(); mediaTimer?.Stop(); BtnPlay.IsEnabled = true; BtnPause.IsEnabled = false; BtnStop.IsEnabled = false; if (LocalAudioPlayer.NaturalDuration.HasTimeSpan) TxtMediaTimer.Text = $"00:00 / {FormatTime(LocalAudioPlayer.NaturalDuration.TimeSpan)}"; }
        private void LocalAudioPlayer_MediaOpened(object sender, RoutedEventArgs e) { if (LocalAudioPlayer.NaturalDuration.HasTimeSpan) TxtMediaTimer.Text = $"00:00 / {FormatTime(LocalAudioPlayer.NaturalDuration.TimeSpan)}"; }
        private void LocalAudioPlayer_MediaEnded(object sender, RoutedEventArgs e) { StopAudioPlayback(); }
        private void MediaTimer_Tick(object? sender, EventArgs e)
        {
            // Adding the '?' in object? matches the official EventHandler delegate contract perfectly
            if (LocalAudioPlayer.NaturalDuration.HasTimeSpan)
            {
                TxtMediaTimer.Text = $"{FormatTime(LocalAudioPlayer.Position)} / {FormatTime(LocalAudioPlayer.NaturalDuration.TimeSpan)}";
            }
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
