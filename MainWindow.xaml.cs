using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using CliWrap;
using CliWrap.EventStream;

#pragma warning disable CS0067

namespace ns_ytdlp_gui
{
    public partial class MainWindow : Window
    {
        private readonly string ytDlpPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Tool", "yt-dlp.exe");
        private readonly string ffmpegPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Tool", "ffmpeg.exe");
        private ObservableCollection<DownloadItem> downloadItems = new();
        private string outputPath = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + @"\Downloads";

        public string OutputPath
        {
            get => outputPath;
            set { outputPath = value; OnPropertyChanged(nameof(OutputPath)); }
        }

        public MainWindow()
        {
            InitializeComponent();
            DataContext = this;
            lstDownloads.ItemsSource = downloadItems;
            txtOutputPath.Text = OutputPath;

            if (!File.Exists(ytDlpPath))
            {
                MessageBox.Show("yt-dlp.exe not found in Tool folder. Please download it and place it there.", "Missing dependency", MessageBoxButton.OK, MessageBoxImage.Error);
                btnDownload.IsEnabled = false;
                btnAddQueue.IsEnabled = false;
            }

            if (!File.Exists(ffmpegPath))
            {
                MessageBox.Show("ffmpeg.exe not found in Tool folder. Video downloads may not merge audio correctly. Please download ffmpeg and place it in the Tool folder.", "Missing ffmpeg", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void Grid_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 1)
                this.DragMove();
        }

        private void BtnMinimize_Click(object sender, RoutedEventArgs e)
        {
            this.WindowState = WindowState.Minimized;
        }

        private void BtnMaximize_Click(object sender, RoutedEventArgs e)
        {
            this.WindowState = this.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }

        private void TxtUrl_TextChanged(object sender, TextChangedEventArgs e)
        {
            placeholder.Visibility = string.IsNullOrEmpty(txtUrl.Text) ? Visibility.Visible : Visibility.Collapsed;
        }

        private void BtnBrowse_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFolderDialog
            {
                Title = "Select download folder",
                InitialDirectory = OutputPath
            };

            if (dialog.ShowDialog() == true)
            {
                OutputPath = dialog.FolderName;
                txtOutputPath.Text = OutputPath;
            }
        }

        private async void BtnDownload_Click(object sender, RoutedEventArgs e)
        {
            var url = txtUrl.Text.Trim();
            var format = ((ComboBoxItem)cmbFormat.SelectedItem).Content.ToString()!;
            await StartDownload(url, format);
        }

        private async void BtnAddQueue_Click(object sender, RoutedEventArgs e)
        {
            var url = txtUrl.Text.Trim();
            var format = ((ComboBoxItem)cmbFormat.SelectedItem).Content.ToString()!;
            var item = new DownloadItem { Title = url, Url = url, Status = "Queued", Format = format, StatusIcon = "⌛", StatusColor = "#FFAAAAAA" };
            downloadItems.Add(item);
            txtUrl.Clear();
            await StartDownload(item);
        }

        private async Task StartDownload(string url, string format)
        {
            var item = new DownloadItem
            {
                Url = url,
                Format = format,
                Status = "Queued",
                StatusIcon = "⌛",
                StatusColor = "#FFAAAAAA"
            };
            downloadItems.Add(item);
            await StartDownload(item);
        }

        private async Task StartDownload(DownloadItem item)
        {
            if (string.IsNullOrWhiteSpace(item.Url)) return;

            item.Status = "Starting...";
            item.StatusIcon = "▼";
            item.StatusColor = "#FF6C8CFF";
            item.ShowProgress = true;
            item.IsDownloading = true;
            txtStatus.Text = $"Starting download: {item.Title}";

            var tempFileName = $"novasix_{Guid.NewGuid():N}";
            var outputTemplate = Path.Combine(OutputPath, $"{tempFileName}.%(ext)s");

            // Argumentos corrigidos para mesclar vídeo e áudio em MP4
            string arguments;
            if (item.Format.Contains("mp3", StringComparison.OrdinalIgnoreCase))
            {
                arguments = $"-x --audio-format mp3 -o \"{outputTemplate}\" --no-playlist \"{item.Url}\"";
            }
            else
            {
                var match = Regex.Match(item.Format, @"\((\d+)p\)");
                string qualityArg = "best";
                if (match.Success)
                {
                    var height = match.Groups[1].Value;
                    // Seleciona o melhor vídeo e áudio, mescla em MP4
                    qualityArg = $"bestvideo[height<={height}]+bestaudio/best[height<={height}]";
                }
                arguments = $"-f \"{qualityArg}\" --merge-output-format mp4 -o \"{outputTemplate}\" --no-playlist \"{item.Url}\"";
            }

            // Se o ffmpeg estiver disponível, adiciona seu local
            if (File.Exists(ffmpegPath))
            {
                arguments += $" --ffmpeg-location \"{ffmpegPath}\"";
            }

            // Token de cancelamento
            item.CancellationTokenSource = new CancellationTokenSource();
            var token = item.CancellationTokenSource.Token;

            string fullLog = "";
            try
            {
                var cmd = Cli.Wrap(ytDlpPath)
                    .WithArguments(arguments)
                    .WithValidation(CommandResultValidation.None);

                await foreach (var cmdEvent in cmd.ListenAsync())
                {
                    if (token.IsCancellationRequested)
                        break;

                    switch (cmdEvent)
                    {
                        case StartedCommandEvent:
                            item.Status = "Downloading...";
                            item.StatusIcon = "▼";
                            item.StatusColor = "#FF6C8CFF";
                            break;
                        case StandardOutputCommandEvent stdOut:
                            fullLog += stdOut.Text + Environment.NewLine;
                            if (stdOut.Text.Contains("%"))
                            {
                                var parts = stdOut.Text.Split('%');
                                if (parts.Length >= 2 && double.TryParse(parts[0].Trim(), out double progress))
                                {
                                    item.Progress = progress;
                                }
                            }
                            break;
                        case StandardErrorCommandEvent stdErr:
                            fullLog += "[STDERR] " + stdErr.Text + Environment.NewLine;
                            break;
                        case ExitedCommandEvent exited:
                            if (token.IsCancellationRequested)
                            {
                                item.Status = "Cancelled";
                                item.StatusIcon = "✗";
                                item.StatusColor = "#FFAAAAAA";
                                item.ShowProgress = false;
                                txtStatus.Text = $"Cancelled: {item.Title}";
                            }
                            else if (exited.ExitCode == 0)
                            {
                                var files = Directory.GetFiles(OutputPath, $"{tempFileName}.*");
                                if (files.Length > 0)
                                {
                                    item.FilePath = files[0];
                                    item.Title = Path.GetFileNameWithoutExtension(item.FilePath);
                                    item.Status = "Completed";
                                    item.StatusIcon = "✓";
                                    item.StatusColor = "#FF4CAF50";
                                    item.Progress = 100;
                                    item.ShowProgress = false;
                                    if (File.Exists(item.FilePath))
                                    {
                                        item.FileSize = FormatFileSize(new FileInfo(item.FilePath).Length);
                                    }
                                    txtStatus.Text = $"Completed: {item.Title}";
                                }
                                else
                                {
                                    item.Status = "File not found";
                                    item.StatusIcon = "✗";
                                    item.StatusColor = "#FFF44336";
                                    item.ShowProgress = false;
                                    txtStatus.Text = "Download finished but file not found.";
                                    MessageBox.Show($"yt-dlp exited successfully, but no file with prefix '{tempFileName}' was found in {OutputPath}.\n\nLog:\n{fullLog}", "Download Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
                                }
                            }
                            else
                            {
                                item.Status = "Failed";
                                item.StatusIcon = "✗";
                                item.StatusColor = "#FFF44336";
                                item.ShowProgress = false;
                                txtStatus.Text = $"Failed: {item.Title}";
                                MessageBox.Show($"yt-dlp failed with exit code {exited.ExitCode}.\n\nLog:\n{fullLog}", "Download Error", MessageBoxButton.OK, MessageBoxImage.Error);
                            }
                            break;
                    }
                }
            }
            catch (OperationCanceledException)
            {
                item.Status = "Cancelled";
                item.StatusIcon = "✗";
                item.StatusColor = "#FFAAAAAA";
                item.ShowProgress = false;
                txtStatus.Text = $"Cancelled: {item.Title}";
            }
            catch (Exception ex)
            {
                item.Status = $"Error: {ex.Message}";
                item.StatusIcon = "✗";
                item.StatusColor = "#FFF44336";
                item.ShowProgress = false;
                txtStatus.Text = "Error occurred";
                MessageBox.Show($"Exception: {ex.Message}\n\nLog:\n{fullLog}", "Download Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                item.IsDownloading = false;
                item.CancellationTokenSource?.Dispose();
            }
        }

        private string FormatFileSize(long bytes)
        {
            string[] sizes = { "B", "KB", "MB", "GB" };
            int order = 0;
            double size = bytes;
            while (size >= 1024 && order < sizes.Length - 1)
            {
                order++;
                size /= 1024;
            }
            return $"{size:0.##} {sizes[order]}";
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged(string propertyName) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    public class DownloadItem : INotifyPropertyChanged
    {
        private string _title = "";
        private string _url = "";
        private string _status = "";
        private string _format = "mp4";
        private double _progress;
        private bool _showProgress;
        private string _fileSize = "";
        private string _filePath = "";
        private string _statusIcon = "";
        private string _statusColor = "#FFFFFFFF";
        private bool _isDownloading;

        public CancellationTokenSource? CancellationTokenSource { get; set; }

        public string Title { get => _title; set { _title = value; OnPropertyChanged(nameof(Title)); } }
        public string Url { get => _url; set { _url = value; OnPropertyChanged(nameof(Url)); } }
        public string Status { get => _status; set { _status = value; OnPropertyChanged(nameof(Status)); } }
        public string Format { get => _format; set { _format = value; OnPropertyChanged(nameof(Format)); } }
        public double Progress { get => _progress; set { _progress = value; OnPropertyChanged(nameof(Progress)); } }
        public bool ShowProgress { get => _showProgress; set { _showProgress = value; OnPropertyChanged(nameof(ShowProgress)); } }
        public string FileSize { get => _fileSize; set { _fileSize = value; OnPropertyChanged(nameof(FileSize)); } }
        public string FilePath { get => _filePath; set { _filePath = value; OnPropertyChanged(nameof(FilePath)); } }
        public string StatusIcon { get => _statusIcon; set { _statusIcon = value; OnPropertyChanged(nameof(StatusIcon)); } }
        public string StatusColor { get => _statusColor; set { _statusColor = value; OnPropertyChanged(nameof(StatusColor)); } }
        public bool IsDownloading
        {
            get => _isDownloading;
            set { _isDownloading = value; OnPropertyChanged(nameof(IsDownloading)); }
        }

        public ICommand OpenCommand => new RelayCommand(_ =>
        {
            if (!string.IsNullOrEmpty(FilePath) && File.Exists(FilePath))
            {
                Process.Start("explorer.exe", $"/select,\"{FilePath}\"");
            }
        });

        public ICommand CancelCommand => new RelayCommand(_ =>
        {
            CancellationTokenSource?.Cancel();
        });

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged(string propertyName) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    public class BoolToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
            (bool)value ? Visibility.Visible : Visibility.Collapsed;

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
            (Visibility)value == Visibility.Visible;
    }

    public class RelayCommand : ICommand
    {
        private readonly Action<object?> _execute;
        public RelayCommand(Action<object?> execute) => _execute = execute;
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => _execute(parameter);
        public event EventHandler? CanExecuteChanged;
    }
}