using App.Library.ViewModels;

using Microsoft.Extensions.Logging;

using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;

namespace App.Library
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        // private NotifyIcon notifyIcon;

        public readonly MainViewModel MainViewModel;

        private readonly ILogger<MainWindow> logger;

        // P/Invoke declarations
        private const int GWL_STYLE = -16;
        private const int WS_MAXIMIZEBOX = 0x00010000;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        public MainWindow(ILogger<MainWindow> logger, MainViewModel mainViewModel) : base()
        {
            this.logger = logger;

            this.InitializeComponent();

            this.MainViewModel = mainViewModel;
            this.MainViewModel.CloseApp = this.Close;

            this.DataContext = this.MainViewModel;
            this.ContentRendered += (_, _) => this.FocusEnrollmentAction();

            this.Dispatcher.UnhandledException += this.Dispatcher_UnhandledException;

            // Disable the maximize button
            this.SourceInitialized += (s, e) =>
            {
                var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
                var currentStyle = GetWindowLong(hwnd, GWL_STYLE);
                SetWindowLong(hwnd, GWL_STYLE, currentStyle & ~WS_MAXIMIZEBOX);
            };
        }

        private void Dispatcher_UnhandledException(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
        {
            this.logger.LogCritical(e.Exception, "Exception not handled by the app");
        }

        private void PageContent_OnTargetUpdated(object sender, DataTransferEventArgs e)
        {
            if (e.TargetObject == this.PageContent && e.Property == ContentControl.ContentProperty)
            {
                this.FocusEnrollmentAction();
            }
            else if (e.TargetObject is TextBlock status && status.DataContext is ConnectViewModel
                && e.Property == TextBlock.TextProperty && !string.IsNullOrWhiteSpace(status.Text))
            {
                UIElementAutomationPeer.CreatePeerForElement(status)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
            }
        }

        private void FocusEnrollmentAction()
        {
            var page = this.PageContent.Content;
            if (page is not ProfileViewModel && page is not CertificateViewModel)
            {
                return;
            }

            // Wait for the new template and navigation button bindings to be applied.
            this.Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
            {
                if (!this.IsActive || !ReferenceEquals(page, this.PageContent.Content))
                {
                    return;
                }

                var action = page is CertificateViewModel ? FindCertificateAction(this.PageContent) ?? this.Next : this.Next;
                if (action.IsVisible && action.IsEnabled)
                {
                    action.Focus();
                }
            }));
        }

        private static Button? FindCertificateAction(DependencyObject element)
        {
            if (element is Button button && button.DataContext is CertificateInstallerViewModel && button.IsVisible && button.IsEnabled)
            {
                return button;
            }

            for (var index = 0; index < VisualTreeHelper.GetChildrenCount(element); index++)
            {
                var action = FindCertificateAction(VisualTreeHelper.GetChild(element, index));
                if (action != null)
                {
                    return action;
                }
            }

            return null;
        }

        private void MainWindow_OnClosing(object? sender, CancelEventArgs e)
        {
            this.MainViewModel.Dispose();
        }

        private void MainWindow_Deactivated(object sender, EventArgs e)
        {
            this.Topmost = false;
        }
    }
}
