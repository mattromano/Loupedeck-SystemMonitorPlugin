namespace Loupedeck.PCMonitorPlugin
{
    using System;
    using System.Timers;
    using Loupedeck.PCMonitorPlugin.Services;

    // This command displays CPU usage as a vertical bar gauge

    public class CPUUsageCommand : PluginDynamicCommand
    {
        private readonly MSIAfterburnerReader _reader;
        private readonly Timer _updateTimer;
        private Single _currentUsage = 0;
        private Boolean _isAvailable = false;

        // Gauge layout constants (90x90 canvas)
        private const Int32 BAR_X = 15;
        private const Int32 BAR_Y = 4;
        private const Int32 BAR_W = 60;
        private const Int32 BAR_H = 66;
        private const Int32 BAR_INSET = 2;

        public CPUUsageCommand()
            : base(displayName: "CPU Usage", description: "Shows CPU usage gauge from MSI Afterburner", groupName: "Individual Metrics")
        {
            this.IsWidget = true;

            this._reader = new MSIAfterburnerReader();

            this._updateTimer = new Timer(500);
            this._updateTimer.Elapsed += this.OnUpdateTimer;
            this._updateTimer.AutoReset = true;
            this._updateTimer.Start();

            PluginLog.Info("CPU Usage Command initialized");
        }

        private void OnUpdateTimer(Object sender, ElapsedEventArgs e)
        {
            try
            {
                if (this._reader.TryGetCPUUsage(out var usage))
                {
                    if (Math.Abs(this._currentUsage - usage) > 0.5f || !this._isAvailable)
                    {
                        this._currentUsage = usage;
                        this._isAvailable = true;
                        this.ActionImageChanged();
                    }
                }
                else
                {
                    if (this._isAvailable)
                    {
                        this._isAvailable = false;
                        this._currentUsage = 0;
                        this.ActionImageChanged();
                    }
                }
            }
            catch (Exception ex)
            {
                PluginLog.Error($"Error updating CPU usage: {ex.Message}");
            }
        }

        protected override void RunCommand(String actionParameter)
        {
            PluginLog.Info($"CPU Usage: {this._currentUsage}%");
        }

        protected override String GetCommandDisplayName(String actionParameter, PluginImageSize imageSize) => null;

        private static BitmapColor GetGaugeColor(Single pct)
        {
            if (pct < 50) return new BitmapColor(0, 200, 80);
            if (pct < 75) return new BitmapColor(240, 200, 0);
            if (pct < 90) return new BitmapColor(240, 130, 0);
            return new BitmapColor(240, 50, 50);
        }

        protected override BitmapImage GetCommandImage(String actionParameter, PluginImageSize imageSize)
        {
            using (var builder = new BitmapBuilder(PluginImageSize.Width90))
            {
                builder.Clear(BitmapColor.Black);

                if (!this._isAvailable)
                {
                    builder.DrawText("CPU", 0, 20, 90, 20, BitmapColor.White, 11);
                    builder.DrawText("N/A", 0, 42, 90, 30, new BitmapColor(100, 100, 100), 14);
                    return builder.ToImage();
                }

                var pct = Math.Max(0, Math.Min(100, this._currentUsage));
                var fillColor = GetGaugeColor(pct);
                var borderColor = new BitmapColor(60, 60, 60);
                var bgColor = new BitmapColor(25, 25, 25);

                // Gauge border
                builder.FillRectangle(BAR_X, BAR_Y, BAR_W, BAR_H, borderColor);

                // Gauge background (inset)
                var innerX = BAR_X + BAR_INSET;
                var innerY = BAR_Y + BAR_INSET;
                var innerW = BAR_W - BAR_INSET * 2;
                var innerH = BAR_H - BAR_INSET * 2;
                builder.FillRectangle(innerX, innerY, innerW, innerH, bgColor);

                // Filled portion from bottom
                var fillH = (Int32)(innerH * pct / 100f);
                if (fillH > 0)
                {
                    builder.FillRectangle(innerX, innerY + innerH - fillH, innerW, fillH, fillColor);
                }

                // Percentage text overlaid on gauge (upper half)
                builder.DrawText($"{pct:F0}%", BAR_X, BAR_Y + 8, BAR_W, 30, BitmapColor.White, 16);

                // "CPU" subtitle below percentage (lower half of gauge)
                builder.DrawText("CPU", BAR_X, BAR_Y + 34, BAR_W, 20, new BitmapColor(200, 200, 200), 11);

                return builder.ToImage();
            }
        }
    }
}
