using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace MiniSnip
{
    internal static class TextExtractor
    {
        private const string HanCharacter = @"[\u3400-\u4dbf\u4e00-\u9fff\uf900-\ufaff]";
        private static readonly Regex SpaceBetweenHanCharacters = new Regex(
            "(?<=" + HanCharacter + ") (?=" + HanCharacter + ")", RegexOptions.CultureInvariant);

        private static readonly Regex LatinLetters = new Regex(@"[A-Za-z\u00c0-\u024f]", RegexOptions.CultureInvariant);
        private static readonly Regex LatinText = new Regex(@"\A[\u0000-\u024f\p{P}\p{Z}\p{M}]*\z", RegexOptions.CultureInvariant);

        internal static Task<string> ExtractAsync(Bitmap screenshot)
        {
            if (screenshot == null)
            {
                throw new ArgumentNullException("screenshot");
            }

            return Task.Run(() => RecognizeAsync(screenshot));
        }

        private static async Task<string> RecognizeAsync(Bitmap screenshot)
        {
            OcrEngine engine;
            try
            {
                engine = OcrEngine.TryCreateFromUserProfileLanguages();
                if (engine == null)
                {
                    var language = OcrEngine.AvailableRecognizerLanguages.FirstOrDefault();
                    if (language != null)
                    {
                        engine = OcrEngine.TryCreateFromLanguage(language);
                    }
                }
            }
            catch (COMException error)
            {
                throw new InvalidOperationException(UiText.Choose(
                    "Windows 文字识别不可用。请检查 Windows OCR 语言包并重试。",
                    "Windows text recognition is unavailable. Check your Windows OCR language packs and try again."), error);
            }

            if (engine == null)
            {
                throw new InvalidOperationException(UiText.Choose(
                    "请在 Windows 中安装所需语言的文字识别（OCR）语言包，然后重试。",
                    "Install a Windows OCR language pack for the language you need, then try again."));
            }

            using (SoftwareBitmap image = ToSoftwareBitmap(screenshot))
            {
                string text = await RecognizeWithAsync(engine, image).ConfigureAwait(false);
                if (!HasLanguage(engine.RecognizerLanguage.LanguageTag, "zh") ||
                    !LatinLetters.IsMatch(text) || !LatinText.IsMatch(text))
                {
                    return text;
                }

                // A Chinese recognizer can split Latin words. Use an English model for Latin-only results.
                try
                {
                    var language = OcrEngine.AvailableRecognizerLanguages
                        .FirstOrDefault(candidate => HasLanguage(candidate.LanguageTag, "en"));
                    OcrEngine english = language == null ? null : OcrEngine.TryCreateFromLanguage(language);
                    if (english != null)
                    {
                        string alternative = await RecognizeWithAsync(english, image).ConfigureAwait(false);
                        if (!string.IsNullOrWhiteSpace(alternative))
                        {
                            return alternative;
                        }
                    }
                }
                catch (COMException)
                {
                    // The initial result remains usable if the secondary recognizer becomes unavailable.
                }
                return text;
            }
        }

        private static bool HasLanguage(string tag, string language)
        {
            return tag.Equals(language, StringComparison.OrdinalIgnoreCase) ||
                tag.StartsWith(language + "-", StringComparison.OrdinalIgnoreCase);
        }

        private static async Task<string> RecognizeWithAsync(OcrEngine engine, SoftwareBitmap image)
        {
            IAsyncOperation<OcrResult> operation = engine.RecognizeAsync(image);
            var completion = new TaskCompletionSource<OcrResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            operation.Completed = (result, status) =>
            {
                try
                {
                    if (status == AsyncStatus.Canceled)
                    {
                        completion.TrySetCanceled();
                    }
                    else
                    {
                        completion.TrySetResult(result.GetResults());
                    }
                }
                catch (Exception error)
                {
                    completion.TrySetException(error);
                }
            };

            try
            {
                OcrResult result = await completion.Task.ConfigureAwait(false);
                return string.Join(Environment.NewLine, result.Lines.Select(
                    line => SpaceBetweenHanCharacters.Replace(line.Text, string.Empty)));
            }
            finally
            {
                operation.Close();
            }
        }

        private static SoftwareBitmap ToSoftwareBitmap(Bitmap screenshot)
        {
            double scale = Math.Min(1d, (double)OcrEngine.MaxImageDimension / Math.Max(screenshot.Width, screenshot.Height));
            int width = Math.Max(1, (int)(screenshot.Width * scale));
            int height = Math.Max(1, (int)(screenshot.Height * scale));
            var bounds = new Rectangle(0, 0, width, height);
            int rowLength = checked(width * 4);
            byte[] pixels = new byte[checked(rowLength * height)];

            using (var bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb))
            {
                using (Graphics graphics = Graphics.FromImage(bitmap))
                {
                    graphics.Clear(Color.White);
                    graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    graphics.DrawImage(screenshot, bounds, new Rectangle(Point.Empty, screenshot.Size), GraphicsUnit.Pixel);
                }

                BitmapData data = bitmap.LockBits(bounds, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try
                {
                    for (int row = 0; row < height; row++)
                    {
                        Marshal.Copy(IntPtr.Add(data.Scan0, row * data.Stride), pixels, row * rowLength, rowLength);
                    }
                }
                finally
                {
                    bitmap.UnlockBits(data);
                }
            }

            using (var writer = new DataWriter())
            {
                writer.WriteBytes(pixels);
                return SoftwareBitmap.CreateCopyFromBuffer(writer.DetachBuffer(), BitmapPixelFormat.Bgra8,
                    width, height, BitmapAlphaMode.Ignore);
            }
        }
    }
}
