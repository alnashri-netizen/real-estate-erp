using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace RealEstateErp
{
    public class HttpRequestContext
    {
        public string Method;
        public string Path;
        public string RawQuery;
        public Dictionary<string, string> Query = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, string> Headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public string Body;
        public string RemoteIp;
    }

    public class HttpResponseData
    {
        public int StatusCode = 200;
        public string ContentType = "application/json; charset=utf-8";
        public byte[] BodyBytes = new byte[0];
        public Dictionary<string, string> ExtraHeaders = new Dictionary<string, string>();
    }

    public class SimpleHttpServer
    {
        private readonly int _port;
        private readonly string _webRoot;
        private readonly Func<HttpRequestContext, HttpResponseData> _apiHandler;
        private TcpListener _listener;
        private volatile bool _running;

        public SimpleHttpServer(int port, string webRoot, Func<HttpRequestContext, HttpResponseData> apiHandler)
        {
            _port = port;
            _webRoot = webRoot;
            _apiHandler = apiHandler;
        }

        public static string ToJson(object obj)
        {
            var js = new JavaScriptSerializer();
            js.MaxJsonLength = int.MaxValue;
            return js.Serialize(obj);
        }

        public static Dictionary<string, object> ParseJsonObject(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            var js = new JavaScriptSerializer();
            js.MaxJsonLength = int.MaxValue;
            var res = js.DeserializeObject(json) as Dictionary<string, object>;
            if (res == null) return new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            return new Dictionary<string, object>(res, StringComparer.OrdinalIgnoreCase);
        }

        public static HttpResponseData JsonResponse(int statusCode, object payload)
        {
            var json = ToJson(payload);
            return new HttpResponseData
            {
                StatusCode = statusCode,
                ContentType = "application/json; charset=utf-8",
                BodyBytes = Encoding.UTF8.GetBytes(json)
            };
        }

        public static HttpResponseData FileResponse(string fileName, string contentType, byte[] data)
        {
            var resp = new HttpResponseData
            {
                StatusCode = 200,
                ContentType = contentType,
                BodyBytes = data
            };
            resp.ExtraHeaders["Content-Disposition"] = "attachment; filename=\"" + fileName + "\"";
            return resp;
        }

        public void Start()
        {
            _listener = new TcpListener(IPAddress.Loopback, _port);
            _listener.Start();
            _running = true;

            var acceptThread = new Thread(AcceptLoop);
            acceptThread.IsBackground = true;
            acceptThread.Start();
        }

        public void Stop()
        {
            _running = false;
            try { if (_listener != null) _listener.Stop(); } catch { }
        }

        private void AcceptLoop()
        {
            while (_running)
            {
                try
                {
                    var client = _listener.AcceptTcpClient();
                    ThreadPool.QueueUserWorkItem(HandleClient, client);
                }
                catch
                {
                    if (!_running) break;
                }
            }
        }

        private void HandleClient(object state)
        {
            var client = (TcpClient)state;
            try
            {
                client.ReceiveTimeout = 15000;
                client.SendTimeout = 15000;
                using (var stream = client.GetStream())
                {
                    var req = ReadRequest(stream, client.Client.RemoteEndPoint);
                    if (req == null) return;

                    HttpResponseData resp;
                    if (req.Method == "OPTIONS")
                    {
                        resp = new HttpResponseData { StatusCode = 204, BodyBytes = new byte[0] };
                    }
                    else if (req.Path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase))
                    {
                        try
                        {
                            resp = _apiHandler(req);
                        }
                        catch (Exception ex)
                        {
                            resp = JsonResponse(500, new { ok = false, error = ex.Message });
                        }
                    }
                    else
                    {
                        resp = ServeStatic(req.Path);
                    }

                    WriteResponse(stream, resp);
                }
            }
            catch { }
            finally
            {
                try { client.Close(); } catch { }
            }
        }

        private HttpRequestContext ReadRequest(NetworkStream stream, EndPoint remoteEp)
        {
            var buffer = new byte[8192];
            var ms = new MemoryStream();
            int headerEnd = -1;

            while (headerEnd < 0)
            {
                int read = stream.Read(buffer, 0, buffer.Length);
                if (read <= 0) return null;
                ms.Write(buffer, 0, read);
                var current = ms.ToArray();
                headerEnd = FindHeaderEnd(current);
                if (ms.Length > 1048576) return null;
            }

            var allBytes = ms.ToArray();
            var headerText = Encoding.UTF8.GetString(allBytes, 0, headerEnd);
            var lines = headerText.Split(new[] { "\r\n" }, StringSplitOptions.None);
            if (lines.Length == 0) return null;

            var firstParts = lines[0].Split(' ');
            if (firstParts.Length < 2) return null;

            var ctx = new HttpRequestContext();
            ctx.Method = firstParts[0].ToUpperInvariant();
            ctx.RemoteIp = remoteEp != null ? remoteEp.ToString() : "127.0.0.1";

            string fullUrl = firstParts[1];
            int qIdx = fullUrl.IndexOf('?');
            if (qIdx >= 0)
            {
                ctx.Path = Uri.UnescapeDataString(fullUrl.Substring(0, qIdx));
                ctx.RawQuery = fullUrl.Substring(qIdx + 1);
                ParseQuery(ctx.RawQuery, ctx.Query);
            }
            else
            {
                ctx.Path = Uri.UnescapeDataString(fullUrl);
            }

            int contentLength = 0;
            for (int i = 1; i < lines.Length; i++)
            {
                int colon = lines[i].IndexOf(':');
                if (colon > 0)
                {
                    var k = lines[i].Substring(0, colon).Trim();
                    var v = lines[i].Substring(colon + 1).Trim();
                    ctx.Headers[k] = v;
                    if (k.Equals("Content-Length", StringComparison.OrdinalIgnoreCase))
                    {
                        int.TryParse(v, out contentLength);
                    }
                }
            }

            int bodyStart = headerEnd + 4;
            int alreadyHave = allBytes.Length - bodyStart;
            string expectVal;
            if (alreadyHave <= 0 && ctx.Headers.TryGetValue("Expect", out expectVal) && expectVal.IndexOf("100-continue", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                var cont = Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n");
                stream.Write(cont, 0, cont.Length);
                stream.Flush();
            }
            if (contentLength > 0)
            {
                var bodyBytes = new byte[contentLength];
                int copyLen = Math.Min(alreadyHave, contentLength);
                if (copyLen > 0) Array.Copy(allBytes, bodyStart, bodyBytes, 0, copyLen);
                int offset = copyLen;
                while (offset < contentLength)
                {
                    int read = stream.Read(bodyBytes, offset, contentLength - offset);
                    if (read <= 0) break;
                    offset += read;
                }
                ctx.Body = Encoding.UTF8.GetString(bodyBytes, 0, offset);
            }
            else
            {
                ctx.Body = "";
            }

            return ctx;
        }

        private static int FindHeaderEnd(byte[] data)
        {
            for (int i = 0; i <= data.Length - 4; i++)
            {
                if (data[i] == 13 && data[i + 1] == 10 && data[i + 2] == 13 && data[i + 3] == 10)
                    return i;
            }
            return -1;
        }

        private static void ParseQuery(string qs, Dictionary<string, string> target)
        {
            if (string.IsNullOrEmpty(qs)) return;
            var pairs = qs.Split('&');
            foreach (var pair in pairs)
            {
                if (string.IsNullOrEmpty(pair)) continue;
                int eq = pair.IndexOf('=');
                if (eq >= 0)
                {
                    var k = Uri.UnescapeDataString(pair.Substring(0, eq).Replace('+', ' '));
                    var v = Uri.UnescapeDataString(pair.Substring(eq + 1).Replace('+', ' '));
                    target[k] = v;
                }
                else
                {
                    target[Uri.UnescapeDataString(pair)] = "";
                }
            }
        }

        private HttpResponseData ServeStatic(string path)
        {
            if (string.IsNullOrEmpty(path) || path == "/") path = "/index.html";
            string rel = path.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
            if (rel.Contains("..")) return JsonResponse(403, new { ok = false, error = "Forbidden" });

            string fullPath = Path.GetFullPath(Path.Combine(_webRoot, rel));
            string rootFull = Path.GetFullPath(_webRoot);
            if (!fullPath.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase) || !File.Exists(fullPath))
            {
                fullPath = Path.Combine(rootFull, "index.html");
                if (!File.Exists(fullPath))
                    return JsonResponse(404, new { ok = false, error = "Not Found" });
            }

            string ext = Path.GetExtension(fullPath).ToLowerInvariant();
            string mime = "application/octet-stream";
            if (ext == ".html") mime = "text/html; charset=utf-8";
            else if (ext == ".css") mime = "text/css; charset=utf-8";
            else if (ext == ".js") mime = "application/javascript; charset=utf-8";
            else if (ext == ".json") mime = "application/json; charset=utf-8";
            else if (ext == ".svg") mime = "image/svg+xml";
            else if (ext == ".png") mime = "image/png";

            return new HttpResponseData
            {
                StatusCode = 200,
                ContentType = mime,
                BodyBytes = File.ReadAllBytes(fullPath)
            };
        }

        private static void WriteResponse(NetworkStream stream, HttpResponseData resp)
        {
            string reason = "OK";
            if (resp.StatusCode == 201) reason = "Created";
            else if (resp.StatusCode == 204) reason = "No Content";
            else if (resp.StatusCode == 400) reason = "Bad Request";
            else if (resp.StatusCode == 401) reason = "Unauthorized";
            else if (resp.StatusCode == 403) reason = "Forbidden";
            else if (resp.StatusCode == 404) reason = "Not Found";
            else if (resp.StatusCode == 409) reason = "Conflict";
            else if (resp.StatusCode == 500) reason = "Internal Server Error";

            var sb = new StringBuilder();
            sb.AppendFormat("HTTP/1.1 {0} {1}\r\n", resp.StatusCode, reason);
            sb.AppendFormat("Content-Type: {0}\r\n", resp.ContentType);
            sb.AppendFormat("Content-Length: {0}\r\n", resp.BodyBytes != null ? resp.BodyBytes.Length : 0);
            sb.Append("Access-Control-Allow-Origin: *\r\n");
            sb.Append("Access-Control-Allow-Methods: GET, POST, PUT, DELETE, OPTIONS\r\n");
            sb.Append("Access-Control-Allow-Headers: Content-Type, Authorization\r\n");
            sb.Append("Cache-Control: no-store\r\n");
            sb.Append("Connection: close\r\n");
            foreach (var kv in resp.ExtraHeaders)
            {
                sb.AppendFormat("{0}: {1}\r\n", kv.Key, kv.Value);
            }
            sb.Append("\r\n");

            var headBytes = Encoding.ASCII.GetBytes(sb.ToString());
            stream.Write(headBytes, 0, headBytes.Length);
            if (resp.BodyBytes != null && resp.BodyBytes.Length > 0)
            {
                stream.Write(resp.BodyBytes, 0, resp.BodyBytes.Length);
            }
            stream.Flush();
        }
    }
}
