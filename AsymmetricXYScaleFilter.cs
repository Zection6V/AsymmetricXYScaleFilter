using OpenTabletDriver;
using OpenTabletDriver.Plugin;
using OpenTabletDriver.Plugin.Attributes;
using OpenTabletDriver.Plugin.DependencyInjection;
using OpenTabletDriver.Plugin.Output;
using OpenTabletDriver.Plugin.Tablet;
using System;
using System.Linq;
using System.Numerics;

namespace AsymmetricXY
{
    [PluginName("Asymmetric XY Scale")]
    public class AsymmetricXYScale : IPositionedPipelineElement<IDeviceReport>
    {
        [Property("X Right Scale"), DefaultPropertyValue(1.0)]
        public double XRightScale { get; set; }

        [Property("X Left Scale"), DefaultPropertyValue(1.0)]
        public double XLeftScale { get; set; }

        [Property("Y Up Scale"), DefaultPropertyValue(1.0)]
        public double YUpScale { get; set; }

        [Property("Y Down Scale"), DefaultPropertyValue(1.0)]
        public double YDownScale { get; set; }

        [Property("Min Abs Delta X"), DefaultPropertyValue(0.01)]
        public double MinAbsDeltaX { get; set; }

        [Property("Min Abs Delta Y"), DefaultPropertyValue(0.01)]
        public double MinAbsDeltaY { get; set; }

        public event Action<IDeviceReport> Emit;

        [Resolved]
        public IDriver Driver { get; set; }

        private OutputModeType _mode = OutputModeType.unknown;
        private Vector2 _lastAbs = Vector2.Zero;
        private bool _hasLastAbs = false;

        public PipelinePosition Position => PipelinePosition.PostTransform;

        public void Consume(IDeviceReport value)
        {
            if (_mode == OutputModeType.unknown) ResolveMode();

            if (value is ITabletReport tr)
            {
                if (_mode == OutputModeType.relative)
                {
                    var dx = tr.Position.X;
                    var dy = tr.Position.Y;

                    if (Math.Abs(dx) < MinAbsDeltaX) dx = 0f;
                    if (Math.Abs(dy) < MinAbsDeltaY) dy = 0f;

                    var sx = dx > 0 ? XRightScale : XLeftScale;
                    var sy = dy < 0 ? YUpScale : YDownScale;

                    tr.Position = new Vector2((float)(dx * sx), (float)(dy * sy));
                    Emit?.Invoke(tr);
                    return;
                }
                else if (_mode == OutputModeType.absolute)
                {
                    if (!_hasLastAbs)
                    {
                        _lastAbs = tr.Position;
                        _hasLastAbs = true;
                        Emit?.Invoke(value);
                        return;
                    }

                    var dx = tr.Position.X - _lastAbs.X;
                    var dy = tr.Position.Y - _lastAbs.Y;

                    if (Math.Abs(dx) < MinAbsDeltaX) dx = 0f;
                    if (Math.Abs(dy) < MinAbsDeltaY) dy = 0f;

                    var sx = dx > 0 ? XRightScale : XLeftScale;
                    var sy = dy < 0 ? YUpScale : YDownScale;

                    var next = new Vector2(
                        _lastAbs.X + (float)(dx * sx),
                        _lastAbs.Y + (float)(dy * sy)
                    );
                    tr.Position = next;
                    _lastAbs = next;
                    Emit?.Invoke(tr);
                    return;
                }
            }

            Emit?.Invoke(value);
        }

        private void ResolveMode()
        {
            if (Driver is Driver drv)
            {
                IOutputMode output = drv.InputDevices
                    .Where(dev => dev?.OutputMode?.Elements?.Contains(this) ?? false)
                    .Select(dev => dev?.OutputMode)
                    .FirstOrDefault();

                if (output is AbsoluteOutputMode) { _mode = OutputModeType.absolute; return; }
                if (output is RelativeOutputMode) { _mode = OutputModeType.relative; return; }
            }
            _mode = OutputModeType.unknown;
        }
    }

    enum OutputModeType
    {
        absolute,
        relative,
        unknown
    }
}
