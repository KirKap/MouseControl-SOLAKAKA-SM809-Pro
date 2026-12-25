using System;
using System.Net;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Linq;
using System.Security.Cryptography;

internal static class Firmware
{
    internal sealed class Result
    {
        public string state, sha;
    }
    internal const string Catalogue = "https://solakaka.com/pages/driver-download";
    const string Original =
        "https://cdn.shopify.com/s/files/1/0665/3758/6849/files/SM809PRO_Firmware_Upgrade.rar?v=1755076115";
    const string KnownSha = "D01DB80735CA0F37105EE00085FF2AD5CCF1790FF1E5A53C6EC794555BEF8FCC";
    static byte[] Fetch(string url, int limit)
    {
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        var req = (HttpWebRequest)WebRequest.Create(url);
        req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
        req.AllowAutoRedirect = false;
        req.CookieContainer = null;
        req.Timeout = 18000;
        req.ReadWriteTimeout = 15000;
        req.UserAgent = "Vector-SM809/1.0";
        req.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
        using (var res = (HttpWebResponse)req.GetResponse())
        {
            if (res.StatusCode != HttpStatusCode.OK || res.ContentLength > limit)
                throw new Exception(L.T("Каталог недоступен или изменился."));
            using (var input = res.GetResponseStream()) using (var ms = new MemoryStream())
            {
                byte[] chunk = new byte[16384];
                int count;
                while ((count = input.Read(chunk, 0, chunk.Length)) > 0)
                {
                    if (ms.Length + count > limit)
                        throw new Exception(L.T("Превышен размер загрузки."));
                    ms.Write(chunk, 0, count);
                }
                return ms.ToArray();
            }
        }
    }
    internal static string Find(string html, bool full)
    {
        string name = full ? "SM809 Pro New Version" : "SM809 Pro";
        var cards = Regex.Matches(html, @"(?is)<article\b[^>]*data-sola-driver-card\b.*?</article>")
                        .Cast<Match>()
                        .Where(m => Regex.IsMatch(m.Value, @"(?is)<h2\b[^>]*>\s*" + name + @"\s*</h2>"))
                        .ToArray();
        if (cards.Length != 1)
            throw new Exception(L.T("В каталоге изменились названия ревизий. Проверьте страницу вручную."));
        var card = cards[0].Value;
        var matches = Regex.Matches(card, @"(?is)<a\s+[^>]*>")
                          .Cast<Match>()
                          .Where(m => m.Value.IndexOf("firmware", StringComparison.OrdinalIgnoreCase) >= 0)
                          .ToArray();
        if (matches.Length == 0 && card.Contains("data-sola-has-firmware=\"false\""))
            return null;
        if (matches.Length == 1)
        {
            var match = Regex.Match(matches[0].Value, "href=\"(https://cdn\\.shopify\\.com/[^\"\\s]+)\"");
            if (match.Success)
                return WebUtility.HtmlDecode(match.Groups[1].Value);
        }
        throw new Exception(L.T("Не удалось однозначно определить файл. Сверьте каталог вручную."));
    }
    public static Result Check(bool full)
    {
        string url = Find(Encoding.UTF8.GetString(Fetch(Catalogue, 3000000)), full);
        string state, sha = null;
        if (url == null)
            state = "absent";
        else if (url != Original)
            state = "different";
        else if (full)
            state = "shared";
        else
        {
            byte[] bytes = Fetch(Original, 16000000);
            if (Encoding.ASCII.GetString(bytes, 0, 4) != "Rar!")
                throw new Exception(L.T("Получен неожиданный формат пакета."));
            using (var hash = SHA256.Create()) sha = BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "");
            state = sha == KnownSha ? "same" : "different";
        }
        return new Result { state = state, sha = sha };
    }
}
