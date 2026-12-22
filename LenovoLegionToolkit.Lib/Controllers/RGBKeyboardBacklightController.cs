using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using LenovoLegionToolkit.Lib.Extensions;
using LenovoLegionToolkit.Lib.Settings;
using LenovoLegionToolkit.Lib.SoftwareDisabler;
using LenovoLegionToolkit.Lib.System;
using LenovoLegionToolkit.Lib.System.Management;
using LenovoLegionToolkit.Lib.Utils;
using Microsoft.Win32.SafeHandles;
using NeoSmart.AsyncLock;

namespace LenovoLegionToolkit.Lib.Controllers;

public class RGBKeyboardBacklightController(RGBKeyboardSettings settings, VantageDisabler vantageDisabler)
{
    private static readonly AsyncLock LogicLock = new();
    private readonly RGBDeviceFactory _deviceFactory = new();

    // Guards the device itself. The animation loop takes only this lock, never LogicLock.
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private CancellationTokenSource? _animationCancellation;
    private volatile bool _animationSuspended;

    public bool ForceDisable
    {
        get => _deviceFactory.ForceDisable;
        set => _deviceFactory.ForceDisable = value;
    }

    public async Task<bool> IsSupportedAsync()
    {
        if (AppFlags.Instance.Debug)
        {
            return true;
        }

        if (AppFlags.Instance.EnableLampArray || AppFlags.Instance.ForceDisableRgbKeyboardSupport)
        {
            return false;
        }

#if MOCK_RGB
        return await Task.FromResult(true);
#else
        return await _deviceFactory.GetHandleAsync().ConfigureAwait(false) is not null;
#endif
    }

    public async Task SetLightControlOwnerAsync(bool enable, bool restorePreset = false)
    {
        using (await LogicLock.LockAsync().ConfigureAwait(false))
        {
            // Releasing ownership must stop frames, even if one of the checks below throws.
            if (!enable)
            {
                await StopAnimationAndWaitForWriteAsync().ConfigureAwait(false);
            }

            try
            {
#if !MOCK_RGB
                _ = await GetHandleOrThrow().ConfigureAwait(false);
#endif

                await ThrowIfVantageEnabled().ConfigureAwait(false);

#if !MOCK_RGB
                await WMI.LenovoGameZoneData.SetLightControlOwnerAsync(enable ? 1 : 0).ConfigureAwait(false);
#endif

                if (restorePreset)
                {
                    await SetCurrentPresetAsync().ConfigureAwait(false);
                }
            }
            catch (Exception)
            {
                throw;
            }
        }
    }

    public async Task<RGBKeyboardBacklightState> GetStateAsync()
    {
        using (await LogicLock.LockAsync().ConfigureAwait(false))
        {
#if !MOCK_RGB
            _ = await GetHandleOrThrow().ConfigureAwait(false);
#endif

            await ThrowIfVantageEnabled().ConfigureAwait(false);

            return settings.Store.State;
        }
    }

    public async Task SetStateAsync(RGBKeyboardBacklightState state)
    {
        using (await LogicLock.LockAsync().ConfigureAwait(false))
        {
#if !MOCK_RGB
            _ = await GetHandleOrThrow().ConfigureAwait(false);
#endif

            await ThrowIfVantageEnabled().ConfigureAwait(false);

            settings.Store.State = state;
            settings.SynchronizeStore();

            await ApplyAsync(state.SelectedPreset, state.Presets).ConfigureAwait(false);
        }
    }

    public async Task SetPresetAsync(RGBKeyboardBacklightPreset preset)
    {
        using (await LogicLock.LockAsync().ConfigureAwait(false))
        {
#if !MOCK_RGB
            _ = await GetHandleOrThrow().ConfigureAwait(false);
#endif

            await ThrowIfVantageEnabled().ConfigureAwait(false);

            var state = settings.Store.State;
            var presets = state.Presets;

            settings.Store.State = new(preset, presets);
            settings.SynchronizeStore();

            await ApplyAsync(preset, presets).ConfigureAwait(false);
        }
    }

    public async Task<RGBKeyboardBacklightPreset> SetNextPresetAsync()
    {
        using (await LogicLock.LockAsync().ConfigureAwait(false))
        {
#if !MOCK_RGB
            _ = await GetHandleOrThrow().ConfigureAwait(false);
#endif

            await ThrowIfVantageEnabled().ConfigureAwait(false);

            var state = settings.Store.State;

            var newPreset = state.SelectedPreset.Next();
            var presets = state.Presets;

            settings.Store.State = new(newPreset, presets);
            settings.SynchronizeStore();

            await ApplyAsync(newPreset, presets).ConfigureAwait(false);

            return newPreset;
        }
    }

    private async Task SetCurrentPresetAsync()
    {
#if !MOCK_RGB
        _ = await GetHandleOrThrow().ConfigureAwait(false);
#endif

        await ThrowIfVantageEnabled().ConfigureAwait(false);

        var state = settings.Store.State;
        await ApplyAsync(state.SelectedPreset, state.Presets).ConfigureAwait(false);
    }

    /// <summary>Stops frame writes before the system suspends. <see cref="ResumeAnimationAsync"/> restarts them.</summary>
    public void SuspendAnimation()
    {
        if (StopAnimation())
        {
            _animationSuspended = true;
        }
    }

    public async Task ResumeAnimationAsync()
    {
        if (!_animationSuspended)
        {
            return;
        }

        await SetLightControlOwnerAsync(true, true).ConfigureAwait(false);
    }

    /// <summary>Stops frame writes on exit, leaving the last frame on the keyboard.</summary>
    public void ShutdownAnimation() => StopAnimation();

    private async Task ApplyAsync(RGBKeyboardBacklightPreset preset, Dictionary<RGBKeyboardBacklightPreset, RGBKeyboardBacklightBacklightPresetDescription> presets)
    {
        await StopAnimationAndWaitForWriteAsync().ConfigureAwait(false);
        _animationSuspended = false;

        if (preset == RGBKeyboardBacklightPreset.Off)
        {
            await SendToDevice(CreateOffState()).ConfigureAwait(false);
            return;
        }

        var description = presets.GetValueOrDefault(preset, RGBKeyboardBacklightBacklightPresetDescription.Default);
        if (!description.Effect.IsContinuousWave())
        {
            await SendToDevice(Convert(description)).ConfigureAwait(false);
            return;
        }

        // The first frame is written here so that device errors reach the caller.
        await SendToDevice(CreateFrame(description, TimeSpan.Zero)).ConfigureAwait(false);

        var cancellation = new CancellationTokenSource();
        _animationCancellation = cancellation;
        var token = cancellation.Token;
        _ = Task.Run(() => AnimateAsync(description, token));
    }

    private bool StopAnimation()
    {
        var cancellation = Interlocked.Exchange(ref _animationCancellation, null);
        cancellation?.Cancel();
        return cancellation is not null;
    }

    private async Task StopAnimationAndWaitForWriteAsync()
    {
        StopAnimation();

        // A frame that is already being written finishes before anything else is sent.
        await _writeLock.WaitAsync().ConfigureAwait(false);
        _writeLock.Release();
    }

    private async Task AnimateAsync(RGBKeyboardBacklightBacklightPresetDescription description, CancellationToken token)
    {
        const int maxFailures = 5;
        var vantageCheckInterval = TimeSpan.FromSeconds(5);

        var stopwatch = Stopwatch.StartNew();
        var lastVantageCheck = TimeSpan.Zero;
        var failures = 0;

        while (!token.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(RGBKeyboardContinuousWave.FrameInterval, token).ConfigureAwait(false);

                if (stopwatch.Elapsed - lastVantageCheck >= vantageCheckInterval)
                {
                    lastVantageCheck = stopwatch.Elapsed;
                    if (await vantageDisabler.GetStatusAsync().ConfigureAwait(false) == SoftwareStatus.Enabled)
                    {
                        Log.Instance.Trace($"Stopping Continuous Wave, Vantage is enabled.");
                        return;
                    }
                }

                await SendToDevice(CreateFrame(description, stopwatch.Elapsed), token).ConfigureAwait(false);
                failures = 0;
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                if (++failures >= maxFailures)
                {
                    Log.Instance.Trace($"Stopping Continuous Wave after {failures} failed frames.", ex);
                    return;
                }
            }
        }
    }

    private static LENOVO_RGB_KEYBOARD_STATE CreateFrame(RGBKeyboardBacklightBacklightPresetDescription preset, TimeSpan elapsed)
    {
        var zones = RGBKeyboardContinuousWave.GetFrame(preset, elapsed);

        return Convert(new(RGBKeyboardBacklightEffect.Static, preset.Speed, preset.Brightness, zones[0], zones[1], zones[2], zones[3]));
    }

    private async Task<SafeFileHandle> GetHandleOrThrow()
    {
        var handle = await _deviceFactory.GetHandleAsync().ConfigureAwait(false);
        return handle ?? throw new InvalidOperationException("RGB Keyboard unsupported");
    }

    private async Task ThrowIfVantageEnabled()
    {
        var vantageStatus = await vantageDisabler.GetStatusAsync().ConfigureAwait(false);
        if (vantageStatus == SoftwareStatus.Enabled)
            throw new InvalidOperationException("Can't manage RGB keyboard with Vantage enabled");
    }

    private async Task SendToDevice(LENOVO_RGB_KEYBOARD_STATE str, CancellationToken token = default)
    {
        await _writeLock.WaitAsync(token).ConfigureAwait(false);
        try
        {
            token.ThrowIfCancellationRequested();

#if !MOCK_RGB
            var handle = await GetHandleOrThrow().ConfigureAwait(false);

            var success = await Task.Run(() => HidUtils.SetFeature(handle, str)).ConfigureAwait(false);

            if (!success)
            {
                _deviceFactory.Dispose();
                throw new InvalidOperationException("Failed to send data to device");
            }
#endif
        }
        finally
        {
            _writeLock.Release();
        }
    }

    private static LENOVO_RGB_KEYBOARD_STATE CreateOffState()
    {
        return new()
        {
            Header = [0xCC, 0x16],
            Unused = new byte[13],
            Padding = 0,
            Effect = 0,
            WaveLTR = 0,
            WaveRTL = 0,
            Brightness = 0,
            Zone1Rgb = new byte[3],
            Zone2Rgb = new byte[3],
            Zone3Rgb = new byte[3],
            Zone4Rgb = new byte[3],
        };
    }

    private static LENOVO_RGB_KEYBOARD_STATE Convert(RGBKeyboardBacklightBacklightPresetDescription preset)
    {
        var result = new LENOVO_RGB_KEYBOARD_STATE
        {
            Header = [0xCC, 0x16],
            Unused = new byte[13],
            Padding = 0x0,
            Zone1Rgb = [0xFF, 0xFF, 0xFF],
            Zone2Rgb = [0xFF, 0xFF, 0xFF],
            Zone3Rgb = [0xFF, 0xFF, 0xFF],
            Zone4Rgb = [0xFF, 0xFF, 0xFF],
            Effect = preset.Effect switch
            {
                RGBKeyboardBacklightEffect.Static => 1,
                RGBKeyboardBacklightEffect.Breath => 3,
                RGBKeyboardBacklightEffect.WaveRTL => 4,
                RGBKeyboardBacklightEffect.WaveLTR => 4,
                RGBKeyboardBacklightEffect.Smooth => 6,
                _ => 0
            },
            WaveRTL = (byte)(preset.Effect == RGBKeyboardBacklightEffect.WaveRTL ? 1 : 0),
            WaveLTR = (byte)(preset.Effect == RGBKeyboardBacklightEffect.WaveLTR ? 1 : 0),
            Brightness = preset.Brightness switch
            {
                RGBKeyboardBacklightBrightness.Low => 1,
                RGBKeyboardBacklightBrightness.High => 2,
                _ => 0
            }
        };


        if (preset.Effect != RGBKeyboardBacklightEffect.Static)
        {
            result.Speed = preset.Speed switch
            {
                RGBKeyboardBacklightSpeed.Slowest => 1,
                RGBKeyboardBacklightSpeed.Slow => 2,
                RGBKeyboardBacklightSpeed.Fast => 3,
                RGBKeyboardBacklightSpeed.Fastest => 4,
                _ => 0
            };
        }

        if (preset.Effect is RGBKeyboardBacklightEffect.Static or RGBKeyboardBacklightEffect.Breath)
        {
            result.Zone1Rgb = [preset.Zone1.R, preset.Zone1.G, preset.Zone1.B];
            result.Zone2Rgb = [preset.Zone2.R, preset.Zone2.G, preset.Zone2.B];
            result.Zone3Rgb = [preset.Zone3.R, preset.Zone3.G, preset.Zone3.B];
            result.Zone4Rgb = [preset.Zone4.R, preset.Zone4.G, preset.Zone4.B];
        }

        return result;
    }
}