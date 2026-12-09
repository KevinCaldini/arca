using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage;
using Windows.Storage.Streams;

namespace Arca
{
    /// <summary>Tira o texto de PDF, Word e fotos (o OCR é o do próprio Windows).</summary>
    public static class TextReader
    {
        public static readonly string[] Extensions = { ".pdf", ".jpg", ".jpeg", ".png", ".docx", ".bmp", ".tif", ".tiff", ".webp" };
        public static bool IsImage(string ext) => ext is ".jpg" or ".jpeg" or ".png" or ".bmp" or ".tif" or ".tiff" or ".webp";

        static OcrEngine _ocr;
        static bool _ocrTried;
        static readonly object OcrGate = new();
        static readonly System.Threading.SemaphoreSlim OcrLock = new(1, 1);

        static OcrEngine Ocr
        {
            get
            {
                lock (OcrGate)
                {
                    if (!_ocrTried)
                    {
                        _ocrTried = true;
                        try
                        {
                            _ocr = OcrEngine.TryCreateFromLanguage(new Windows.Globalization.Language("pt-BR"))
                                   ?? OcrEngine.TryCreateFromUserProfileLanguages();
                        }
                        catch (Exception ex) { Log.Write("ocr: " + ex.Message); }
                    }
                    return _ocr;
                }
            }
        }

        public static bool OcrAvailable => Ocr != null;

        /// <summary>Texto do arquivo (até ~12 mil letras). PDF grande demais (livro, manual) volta null.</summary>
        public static async Task<string> ReadAsync(string path, bool allowOcr)
        {
            var ext = Path.GetExtension(path).ToLowerInvariant();
            try
            {
                if (ext == ".pdf") return await ReadPdfAsync(path, allowOcr);
                if (ext == ".docx") return ReadDocx(path);
                if (IsImage(ext) && allowOcr) return await OcrFileAsync(path);
            }
            catch (Exception ex) { Log.Write("ler " + ext + ": " + ex.GetType().Name); }
            return "";
        }

        static async Task<string> ReadPdfAsync(string path, bool allowOcr)
        {
            string text = "";
            int pages = 0;
            try
            {
                using var doc = UglyToad.PdfPig.PdfDocument.Open(path, new UglyToad.PdfPig.ParsingOptions { UseLenientParsing = true, SkipMissingFonts = true });
                pages = doc.NumberOfPages;
                if (pages > 60) return null;
                var sb = new StringBuilder();
                for (int i = 1; i <= Math.Min(3, pages); i++)
                {
                    var page = doc.GetPage(i);
                    string t;
                    try { t = UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor.ContentOrderTextExtractor.GetText(page); }
                    catch { t = string.Join(" ", page.GetWords().Select(w => w.Text)); }
                    sb.AppendLine(t);
                    if (sb.Length > 12000) break;
                }
                text = sb.ToString();
            }
            catch (Exception ex) { Log.Write("pdf: " + ex.GetType().Name); }

            // PDF escaneado (só imagem): lê a primeira página com o OCR do Windows
            if (allowOcr && text.Count(char.IsLetter) < 40 && Ocr != null)
            {
                try
                {
                    var file = await StorageFile.GetFileFromPathAsync(path);
                    var pdf = await Windows.Data.Pdf.PdfDocument.LoadFromFileAsync(file);
                    if (pdf.PageCount > 60) return null;
                    using var page = pdf.GetPage(0);
                    using var ms = new InMemoryRandomAccessStream();
                    await page.RenderToStreamAsync(ms, new Windows.Data.Pdf.PdfPageRenderOptions { DestinationWidth = 1700 });
                    var dec = await BitmapDecoder.CreateAsync(ms);
                    using var bmp = await dec.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);
                    text += "\n" + await RecognizeAsync(bmp);
                }
                catch (Exception ex) { Log.Write("pdf-ocr: " + ex.GetType().Name); }
            }
            return text;
        }

        static string ReadDocx(string path)
        {
            using var z = ZipFile.OpenRead(path);
            var e = z.GetEntry("word/document.xml");
            if (e == null) return "";
            using var r = new StreamReader(e.Open());
            var xml = r.ReadToEnd();
            if (xml.Length > 400_000) xml = xml.Substring(0, 400_000);
            xml = Regex.Replace(xml, @"</w:p>", "\n");
            xml = Regex.Replace(xml, @"<w:tab/>", " ");
            xml = Regex.Replace(xml, @"<[^>]+>", "");
            var t = WebUtility.HtmlDecode(xml);
            return t.Length > 12000 ? t.Substring(0, 12000) : t;
        }

        static async Task<string> OcrFileAsync(string path)
        {
            if (Ocr == null) return "";
            var file = await StorageFile.GetFileFromPathAsync(path);
            using var stream = await file.OpenReadAsync();
            var dec = await BitmapDecoder.CreateAsync(stream);
            uint w = dec.OrientedPixelWidth, h = dec.OrientedPixelHeight;
            if (w < 300 || h < 200) return "";   // ícone, figurinha
            double scale = Math.Min(1.0, 2200.0 / Math.Max(w, h));
            var tr = new BitmapTransform();
            if (scale < 1.0)
            {
                // a escala vale para a imagem antes de girar
                tr.ScaledWidth = (uint)Math.Max(1, dec.PixelWidth * scale);
                tr.ScaledHeight = (uint)Math.Max(1, dec.PixelHeight * scale);
                tr.InterpolationMode = BitmapInterpolationMode.Fant;
            }
            using var bmp = await dec.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, tr,
                ExifOrientationMode.RespectExifOrientation, ColorManagementMode.DoNotColorManage);
            return await RecognizeAsync(bmp);
        }

        static async Task<string> RecognizeAsync(SoftwareBitmap bmp)
        {
            var eng = Ocr;
            if (eng == null) return "";
            if (bmp.PixelWidth > OcrEngine.MaxImageDimension || bmp.PixelHeight > OcrEngine.MaxImageDimension) return "";
            Windows.Media.Ocr.OcrResult res;
            await OcrLock.WaitAsync();
            try { res = await eng.RecognizeAsync(bmp); }
            finally { OcrLock.Release(); }
            var sb = new StringBuilder();
            foreach (var line in res.Lines) sb.AppendLine(line.Text);
            return sb.ToString();
        }
    }
}
