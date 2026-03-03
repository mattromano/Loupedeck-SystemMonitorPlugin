namespace Loupedeck.PCMonitorPlugin
{
    using System;
    using System.Timers;
    using Loupedeck.PCMonitorPlugin.Services;

    // This command displays a rolling temperature graph for CPU and GPU

    public class TempGraphCommand : PluginDynamicCommand
    {
        private readonly MSIAfterburnerReader _reader;
        private readonly Timer _updateTimer;

        private Single _cpuTemp = 0;
        private Single _gpuTemp = 0;
        private Boolean _isAvailable = false;

        // Graph layout (90x90 canvas)
        private const Int32 GRAPH_X = 5;
        private const Int32 GRAPH_Y = 14;
        private const Int32 GRAPH_W = 80;
        private const Int32 GRAPH_H = 56;

        // Temperature range
        private const Single TEMP_MIN = 20f;
        private const Single TEMP_MAX = 100f;

        // Rolling history buffers
        private readonly Single[] _cpuHistory = new Single[GRAPH_W];
        private readonly Single[] _gpuHistory = new Single[GRAPH_W];
        private Int32 _historyCount = 0;

        // Colors
        private static readonly BitmapColor CpuColor = new BitmapColor(100, 160, 255);
        private static readonly BitmapColor GpuColor = new BitmapColor(100, 255, 160);
        private static readonly BitmapColor GridColor = new BitmapColor(35, 35, 35);
        private static readonly BitmapColor GraphBgColor = new BitmapColor(15, 15, 15);
        private static readonly BitmapColor BorderColor = new BitmapColor(50, 50, 50);

        public TempGraphCommand()
            : base(displayName: "Temp Graph", description: "Shows CPU and GPU temperature graph", groupName: "System Monitor")
        {
            this.IsWidget = true;

            this._reader = new MSIAfterburnerReader();

            this._updateTimer = new Timer(1000); // 1 second per data point
            this._updateTimer.Elapsed += this.OnUpdateTimer;
            this._updateTimer.AutoReset = true;
            this._updateTimer.Start();

            PluginLog.Info("Temp Graph Command initialized");
        }

        private void OnUpdateTimer(Object sender, ElapsedEventArgs e)
        {
            try
            {
                var hasCpu = this._reader.TryGetCPUTemperature(out var cpuTemp, out _);
                var hasGpu = this._reader.TryGetGPUTemperature(out var gpuTemp, out _);

                if (hasCpu || hasGpu)
                {
                    if (hasCpu) this._cpuTemp = cpuTemp;
                    if (hasGpu) this._gpuTemp = gpuTemp;

                    // Shift history left and append new values
                    Array.Copy(this._cpuHistory, 1, this._cpuHistory, 0, GRAPH_W - 1);
                    Array.Copy(this._gpuHistory, 1, this._gpuHistory, 0, GRAPH_W - 1);
                    this._cpuHistory[GRAPH_W - 1] = this._cpuTemp;
                    this._gpuHistory[GRAPH_W - 1] = this._gpuTemp;

                    if (this._historyCount < GRAPH_W)
                    {
                        this._historyCount++;
                    }

                    this._isAvailable = true;
                    this.ActionImageChanged();
                }
                else
                {
                    if (this._isAvailable)
                    {
                        this._isAvailable = false;
                        this.ActionImageChanged();
                    }
                }
            }
            catch (Exception ex)
            {
                PluginLog.Error($"Error updating temp graph: {ex.Message}");
            }
        }

        protected override void RunCommand(String actionParameter)
        {
            PluginLog.Info($"Temps - CPU: {this._cpuTemp}°C, GPU: {this._gpuTemp}°C");
        }

        protected override String GetCommandDisplayName(String actionParameter, PluginImageSize imageSize) => null;

        private Int32 TempToY(Single temp)
        {
            var clamped = Math.Max(TEMP_MIN, Math.Min(TEMP_MAX, temp));
            var ratio = (clamped - TEMP_MIN) / (TEMP_MAX - TEMP_MIN);
            return GRAPH_Y + GRAPH_H - 1 - (Int32)(ratio * (GRAPH_H - 1));
        }

        protected override BitmapImage GetCommandImage(String actionParameter, PluginImageSize imageSize)
        {
            using (var builder = new BitmapBuilder(PluginImageSize.Width90))
            {
                builder.Clear(BitmapColor.Black);

                if (!this._isAvailable)
                {
                    builder.DrawText("TEMP", 0, 20, 90, 20, BitmapColor.White, 11);
                    builder.DrawText("N/A", 0, 42, 90, 30, new BitmapColor(100, 100, 100), 14);
                    return builder.ToImage();
                }

                // Current values at top — CPU left, GPU right
                builder.DrawText($"C:{this._cpuTemp:F0}°", 0, 1, 45, 12, CpuColor, 9);
                builder.DrawText($"G:{this._gpuTemp:F0}°", 45, 1, 45, 12, GpuColor, 9);

                // Graph border
                builder.FillRectangle(GRAPH_X - 1, GRAPH_Y - 1, GRAPH_W + 2, GRAPH_H + 2, BorderColor);

                // Graph background
                builder.FillRectangle(GRAPH_X, GRAPH_Y, GRAPH_W, GRAPH_H, GraphBgColor);

                // Horizontal grid lines at 40°C, 60°C, 80°C
                for (var gridTemp = 40f; gridTemp <= 80f; gridTemp += 20f)
                {
                    var gridY = this.TempToY(gridTemp);
                    builder.FillRectangle(GRAPH_X, gridY, GRAPH_W, 1, GridColor);
                }

                // Draw temperature lines
                var startIdx = GRAPH_W - this._historyCount;
                for (var i = startIdx; i < GRAPH_W; i++)
                {
                    var x = GRAPH_X + i;

                    // CPU data point (draw 1x2 for visibility)
                    var cpuY = this.TempToY(this._cpuHistory[i]);
                    builder.FillRectangle(x, cpuY - 1, 1, 2, CpuColor);

                    // GPU data point
                    var gpuY = this.TempToY(this._gpuHistory[i]);
                    builder.FillRectangle(x, gpuY - 1, 1, 2, GpuColor);
                }

                // Scale labels on right edge
                builder.DrawText("100", GRAPH_X + GRAPH_W - 20, GRAPH_Y, 20, 10, GridColor, 7);
                builder.DrawText("20", GRAPH_X + GRAPH_W - 14, GRAPH_Y + GRAPH_H - 10, 14, 10, GridColor, 7);

                // "TEMP" label at bottom
                builder.DrawText("TEMP", 0, 74, 90, 16, new BitmapColor(150, 150, 150), 9);

                return builder.ToImage();
            }
        }
    }
}
