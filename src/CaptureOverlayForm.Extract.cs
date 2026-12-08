using System;
using System.Drawing;
using System.Windows.Forms;

namespace MiniSnip
{
    internal sealed partial class CaptureOverlayForm
    {
        private async void OnExtractRequested(object sender, EventArgs eventArgs)
        {
            if (_lockedSelection.IsEmpty || !_annotationToolbar.CanExtract)
            {
                return;
            }

            _annotationToolbar.CanExtract = false;
            try
            {
                string text;
                using (Bitmap selection = _screenBitmap.Clone(_lockedSelection, _screenBitmap.PixelFormat))
                {
                    text = await TextExtractor.ExtractAsync(selection);
                }
                if (IsDisposed || Disposing)
                {
                    return;
                }

                if (string.IsNullOrWhiteSpace(text))
                {
                    MessageBox.Show(this, UiText.Choose("没识别到文字。请框选一块文字更清晰的区域。",
                        "No text was recognized. Select an area with clearer text."),
                        Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    using (var result = new ExtractedTextDialog(text))
                    {
                        result.ShowDialog(this);
                    }
                }
            }
            catch (Exception error)
            {
                if (!IsDisposed && !Disposing)
                {
                    MessageBox.Show(this, UiText.Choose("提取文字失败", "Text extraction failed")
                        + Environment.NewLine + error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            finally
            {
                if (!IsDisposed && !Disposing)
                {
                    _annotationToolbar.CanExtract = true;
                }
            }
        }
    }
}
