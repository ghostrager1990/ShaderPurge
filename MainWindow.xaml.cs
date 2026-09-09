using System;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Media.Animation;
using Microsoft.Win32;
using ShaderPurge.ViewModels;
using Wpf.Ui.Controls;

namespace ShaderPurge
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : FluentWindow
    {
        private System.Windows.Forms.NotifyIcon? _notifyIcon;

        public MainWindow()
        {
            InitializeComponent();
            InitializeTrayIcon();

            if (DataContext is MainViewModel vm)
            {
                vm.PropertyChanged += Vm_PropertyChanged;
                vm.Automation.NotificationRequested += (title, message) =>
                {
                    Dispatcher.Invoke(() =>
                    {
                        _notifyIcon?.ShowBalloonTip(4000, title, message, System.Windows.Forms.ToolTipIcon.Info);
                    });
                };
            }
        }

        private void InitializeTrayIcon()
        {
            try
            {
                System.Drawing.Icon? appIcon = null;
                try
                {
                    var iconUri = new Uri("pack://application:,,,/ShaderPurge;component/Assets/app.ico", UriKind.Absolute);
                    var streamInfo = System.Windows.Application.GetResourceStream(iconUri);
                    if (streamInfo != null)
                    {
                        using var stream = streamInfo.Stream;
                        appIcon = new System.Drawing.Icon(stream);
                    }
                }
                catch
                {
                }

                if (appIcon == null)
                {
                    try
                    {
                        var iconPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "app.ico");
                        if (File.Exists(iconPath))
                        {
                            appIcon = new System.Drawing.Icon(iconPath);
                        }
                    }
                    catch
                    {
                    }
                }

                _notifyIcon = new System.Windows.Forms.NotifyIcon
                {
                    Text = "ShaderPurge - GPU Shader Cache Manager",
                    Icon = appIcon ?? System.Drawing.SystemIcons.Shield,
                    Visible = true
                };

                var menu = new System.Windows.Forms.ContextMenuStrip();
                menu.Items.Add("Open ShaderPurge", null, (s, e) => ShowAndActivate());
                menu.Items.Add("Quick Scan", null, (s, e) =>
                {
                    ShowAndActivate();
                    if (DataContext is MainViewModel vm)
                    {
                        _ = vm.ScanCachesAsync();
                    }
                });
                menu.Items.Add("Purge Selected Caches", null, (s, e) =>
                {
                    ShowAndActivate();
                    if (DataContext is MainViewModel vm)
                    {
                        _ = vm.PurgeSelectedAsync();
                    }
                });
                menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
                menu.Items.Add("Exit", null, (s, e) =>
                {
                    if (_notifyIcon != null)
                    {
                        _notifyIcon.Visible = false;
                        _notifyIcon.Dispose();
                        _notifyIcon = null;
                    }
                    System.Windows.Application.Current.Shutdown();
                });

                _notifyIcon.ContextMenuStrip = menu;
                _notifyIcon.DoubleClick += (s, e) => ShowAndActivate();
            }
            catch
            {
                // Ignore tray icon failures if non-interactive
            }
        }

        private void ShowAndActivate()
        {
            Show();
            WindowState = WindowState.Normal;
            Activate();
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            if (DataContext is MainViewModel vm && vm.CloseActionIndex == 1 && _notifyIcon != null)
            {
                e.Cancel = true;
                Hide();
                if (vm.ShowCloseToTrayNotice)
                {
                    _notifyIcon.ShowBalloonTip(2500, "ShaderPurge", "Minimized to system tray. Double-click to open.", System.Windows.Forms.ToolTipIcon.Info);
                }
                return;
            }

            base.OnClosing(e);
        }

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);

            if (_notifyIcon != null)
            {
                _notifyIcon.Visible = false;
                _notifyIcon.Dispose();
                _notifyIcon = null;
            }

            if (DataContext is IDisposable disposable)
            {
                disposable.Dispose();
            }

            try
            {
                System.Windows.Application.Current?.Shutdown();
            }
            catch
            {
            }
        }

        private void Vm_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(MainViewModel.SelectedFilter) ||
                e.PropertyName == nameof(MainViewModel.IsScanning))
            {
                PlayListEntranceAnimation();
            }
        }

        private void PlayListEntranceAnimation()
        {
            if (FindResource("ListEntranceAnimation") is Storyboard sb)
            {
                sb.Begin(this);
            }
        }

        private void AddCustomFolder_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new OpenFolderDialog
                {
                    Title = "Select Game or Custom Shader Cache Folder",
                    Multiselect = false
                };

                if (dialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(dialog.FolderName))
                {
                    if (DataContext is MainViewModel vm)
                    {
                        vm.AddCustomDirectory(dialog.FolderName);
                    }
                }
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Could not open folder picker: {ex.Message}", "ShaderPurge", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            }
        }

        private void Window_DragOver(object sender, System.Windows.DragEventArgs e)
        {
            if (e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop))
            {
                e.Effects = System.Windows.DragDropEffects.Copy;
            }
            else
            {
                e.Effects = System.Windows.DragDropEffects.None;
            }
            e.Handled = true;
        }

        private void Window_Drop(object sender, System.Windows.DragEventArgs e)
        {
            if (e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop))
            {
                var files = (string[])e.Data.GetData(System.Windows.DataFormats.FileDrop);
                if (files != null && files.Length > 0 && DataContext is MainViewModel vm)
                {
                    foreach (var file in files)
                    {
                        if (Directory.Exists(file))
                        {
                            vm.AddCustomDirectory(file);
                        }
                        else if (File.Exists(file))
                        {
                            var dir = Path.GetDirectoryName(file);
                            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                            {
                                vm.AddCustomDirectory(dir);
                            }
                        }
                    }
                }
            }
        }
    }
}