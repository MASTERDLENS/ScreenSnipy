using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using ScreenRecorderLib;

namespace MiniSnip
{
    internal enum RecordingAudio
    {
        System,
        Microphone,
        SystemAndMicrophone
    }

    internal sealed class RecordingFailedEventArgs : EventArgs
    {
        internal RecordingFailedEventArgs(string message)
        {
            Message = message;
        }

        internal string Message { get; private set; }
    }

    internal sealed class RecordingSession : IDisposable
    {
        private readonly Rectangle _screenRegion;
        private readonly string _destinationPath;
        private readonly string _temporaryPath;
        private readonly RecordingAudio _audio;
        private readonly bool _replaceExisting;
        private readonly object _completionLock = new object();

        private Recorder _recorder;
        private volatile bool _hasAudioSignal;
        private volatile bool _allAudioSourcesObserved;
        private bool _disposed;
        private bool _finished;
        private bool _keepTemporaryRecording;

        internal RecordingSession(Rectangle screenRegion, string path, RecordingAudio audio)
        {
            _screenRegion = screenRegion;
            _destinationPath = Path.GetFullPath(path);
            _temporaryPath = Path.Combine(Path.GetDirectoryName(_destinationPath),
                ".screensnipy-" + Guid.NewGuid().ToString("N") + ".partial.mp4");
            _replaceExisting = File.Exists(_destinationPath);
            _audio = audio;
        }

        internal event EventHandler Completed;
        internal event EventHandler<RecordingFailedEventArgs> Failed;

        internal void Start()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException("RecordingSession");
            }
            if (_recorder != null)
            {
                throw new InvalidOperationException(UiText.Choose("录屏已经启动。", "Recording has already started."));
            }

            _recorder = Recorder.CreateRecorder(CreateOptions());
            _recorder.OnRecordingComplete += OnRecordingComplete;
            _recorder.OnRecordingFailed += OnRecordingFailed;
            _recorder.OnAudioPacketRecorded += OnAudioPacketRecorded;
            _recorder.Record(_temporaryPath);
        }

        internal void Stop()
        {
            if (_recorder != null)
            {
                // The library finishes writing the MP4 asynchronously.
                _recorder.Stop();
            }
        }

        public void Dispose()
        {
            lock (_completionLock)
            {
                if (_disposed)
                {
                    return;
                }
                _disposed = true;
            }

            try
            {
                if (_recorder != null)
                {
                    _recorder.Dispose();
                    _recorder = null;
                }
            }
            finally
            {
                DeleteTemporaryRecording();
            }
        }

        private RecorderOptions CreateOptions()
        {
            if (_screenRegion.Width < 2 || _screenRegion.Height < 2)
            {
                throw new InvalidOperationException(UiText.Choose(
                    "录制区域太小，请重新框选。", "The recording area is too small. Select a larger area."));
            }

            Screen monitor = Array.Find(Screen.AllScreens, screen => screen.Bounds.Contains(_screenRegion));
            if (monitor == null)
            {
                throw new InvalidOperationException(UiText.Choose(
                    "请在同一个显示器内框选录制区域。", "Select a recording area within one monitor."));
            }

            var display = new DisplayRecordingSource(monitor.DeviceName)
            {
                RecorderApi = RecorderApi.WindowsGraphicsCapture
            };
            var crop = new ScreenRect(_screenRegion.Left - monitor.Bounds.Left,
                _screenRegion.Top - monitor.Bounds.Top, _screenRegion.Width, _screenRegion.Height);

            return new RecorderOptions
            {
                SourceOptions = new SourceOptions { RecordingSources = { display } },
                OutputOptions = new OutputOptions { RecorderMode = RecorderMode.Video, SourceRect = crop },
                VideoEncoderOptions = new VideoEncoderOptions
                {
                    Framerate = 30,
                    Encoder = new H264VideoEncoder(),
                    IsMp4FastStartEnabled = true
                },
                AudioOptions = new AudioOptions
                {
                    IsAudioEnabled = true,
                    Channels = AudioChannels.Stereo,
                    Bitrate = AudioBitrate.bitrate_128kbps,
                    AudioSources = GetAudioSources()
                }
            };
        }

        private List<AudioSourceBase> GetAudioSources()
        {
            var devices = new List<AudioSourceBase>();
            if (_audio == RecordingAudio.System || _audio == RecordingAudio.SystemAndMicrophone)
            {
                var output = Recorder.GetSystemAudioLoopbackDevices().Find(device => device.IsDefaultDevice);
                if (output == null)
                {
                    throw new InvalidOperationException(UiText.Choose(
                        "找不到默认播放设备。请在 Windows 声音设置中选择输出设备。",
                        "No default playback device is available. Select an output device in Windows sound settings."));
                }
                devices.Add(output);
            }
            if (_audio == RecordingAudio.Microphone || _audio == RecordingAudio.SystemAndMicrophone)
            {
                var input = Recorder.GetSystemAudioCaptureDevices().Find(device => device.IsDefaultDevice);
                if (input == null)
                {
                    throw new InvalidOperationException(UiText.Choose(
                        "找不到默认麦克风。请连接麦克风并在 Windows 声音设置中选择它。",
                        "No default microphone is available. Connect a microphone and select it in Windows sound settings."));
                }
                devices.Add(input);
            }
            if (devices.Count == 0)
            {
                throw new ArgumentOutOfRangeException("audio");
            }
            return devices;
        }

        private void OnAudioPacketRecorded(object sender, AudioDataRecordedEventArgs args)
        {
            // The library reports active sources and the peak of the PCM mix even with raw audio previews disabled.
            if (args.AudioData == null)
            {
                return;
            }
            if (args.AudioData.Sources.Count == (_audio == RecordingAudio.SystemAndMicrophone ? 2 : 1))
            {
                _allAudioSourcesObserved = true;
            }
            if (args.AudioData.Gain > 0)
            {
                _hasAudioSignal = true;
            }
        }

        private void OnRecordingComplete(object sender, RecordingCompleteEventArgs args)
        {
            QueueCompletion(null);
        }

        private void OnRecordingFailed(object sender, ScreenRecorderLib.RecordingFailedEventArgs args)
        {
            QueueCompletion(UiText.Choose("录屏失败。", "Recording failed.") + Environment.NewLine + args.Error);
        }

        private void QueueCompletion(string error)
        {
            // A subscriber may dispose the recorder, which must happen outside its native callback.
            ThreadPool.QueueUserWorkItem(delegate { Finish(error); });
        }

        private void Finish(string error)
        {
            lock (_completionLock)
            {
                if (_disposed || _finished)
                {
                    return;
                }
                _finished = true;

                if (error == null)
                {
                    error = SaveCompletedRecording();
                }
            }

            if (error != null)
            {
                DeleteTemporaryRecording();
                var failed = Failed;
                if (failed != null)
                {
                    failed(this, new RecordingFailedEventArgs(error));
                }
                return;
            }

            var completed = Completed;
            if (completed != null)
            {
                completed(this, EventArgs.Empty);
            }
        }

        private string SaveCompletedRecording()
        {
            if (!_allAudioSourcesObserved)
            {
                return UiText.Choose("无法从所有已选音源录音。请检查 Windows 声音设置和麦克风权限。",
                    "Could not capture all selected audio sources. Check Windows sound settings and microphone access.");
            }
            if (!_hasAudioSignal)
            {
                return UiText.Choose("没有检测到声音。请检查音源并在录屏期间播放声音或对麦克风讲话。",
                    "No sound was detected. Check the selected source and play sound or speak into the microphone while recording.");
            }

            try
            {
                var temporaryFile = new FileInfo(_temporaryPath);
                if (!temporaryFile.Exists || temporaryFile.Length == 0)
                {
                    return UiText.Choose("录屏未生成有效的 MP4 文件。", "Recording did not produce a valid MP4 file.");
                }
                if (_replaceExisting && File.Exists(_destinationPath))
                {
                    File.Replace(_temporaryPath, _destinationPath, null);
                }
                else
                {
                    File.Move(_temporaryPath, _destinationPath);
                }
                return null;
            }
            catch (IOException error)
            {
                return PreserveTemporaryRecording(error);
            }
            catch (UnauthorizedAccessException error)
            {
                return PreserveTemporaryRecording(error);
            }
        }

        private string PreserveTemporaryRecording(Exception error)
        {
            _keepTemporaryRecording = File.Exists(_temporaryPath);
            if (_keepTemporaryRecording)
            {
                return UiText.Choose("无法保存到选定路径。录屏已保留在", "Could not save to the selected path. The recording is available at")
                    + Environment.NewLine + _temporaryPath + Environment.NewLine + error.Message;
            }
            return UiText.Choose("无法保存录屏。", "Could not save the recording.") + Environment.NewLine + error.Message;
        }

        private void DeleteTemporaryRecording()
        {
            if (_keepTemporaryRecording)
            {
                return;
            }
            try
            {
                File.Delete(_temporaryPath);
            }
            catch (IOException)
            {
                // The destination can be unavailable during cleanup.
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
