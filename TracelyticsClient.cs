using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace Tracelytics.DotNet
{
    public class TracelyticsOptions
    {
        public string Dsn { get; set; } = string.Empty;
        public string Endpoint { get; set; } = "http://localhost:8080/api/v1/store";
        public string Environment { get; set; } = "production";
        public string Release { get; set; } = "1.0.0";
        public bool Enabled { get; set; } = true;
    }

    public class TracelyticsClient
    {
        private readonly TracelyticsOptions _options;
        private static readonly HttpClient _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };

        public TracelyticsClient(TracelyticsOptions options)
        {
            _options = options;
        }

        public async Task<string?> CaptureExceptionAsync(Exception exception, IDictionary<string, object>? requestContext = null)
        {
            if (!_options.Enabled || string.IsNullOrWhiteSpace(_options.Dsn))
                return null;

            try
            {
                var st = new StackTrace(exception, true);
                var frames = new List<object>();

                foreach (var frame in st.GetFrames())
                {
                    var method = frame.GetMethod();
                    var fileName = frame.GetFileName();

                    frames.Add(new
                    {
                        file = !string.IsNullOrEmpty(fileName) ? System.IO.Path.GetFileName(fileName) : "unknown",
                        abs_path = fileName ?? string.Empty,
                        line = frame.GetFileLineNumber(),
                        function = method?.Name ?? "unknown",
                        @class = method?.DeclaringType?.FullName ?? string.Empty
                    });
                }

                var culprit = frames.Count > 0 ? $"{((dynamic)frames[0]).file}:{((dynamic)frames[0]).line}" : "Program.cs:1";

                var payload = new
                {
                    title = $"{exception.GetType().Name}: {exception.Message}",
                    culprit = culprit,
                    severity = "critical",
                    type = "error",
                    environment = _options.Environment,
                    release = _options.Release,
                    timestamp = DateTime.UtcNow.ToString("o"),
                    stacktrace = new { frames },
                    request_context = requestContext ?? new Dictionary<string, object>(),
                    tags = new Dictionary<string, object>
                    {
                        { "platform", "dotnet" },
                        { "dotnet_version", Environment.Version.ToString() }
                    }
                };

                var json = JsonSerializer.Serialize(payload);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                var request = new HttpRequestMessage(HttpMethod.Post, _options.Endpoint) { Content = content };
                request.Headers.Add("Authorization", $"Bearer {_options.Dsn}");
                request.Headers.Add("X-Tracelytics-SDK", "tracelytics-dotnet/1.0.0");

                var response = await _httpClient.SendAsync(request);
                if (response.IsSuccessStatusCode)
                {
                    var responseJson = await response.Content.ReadAsStringAsync();
                    using var doc = JsonDocument.Parse(responseJson);
                    if (doc.RootElement.TryGetProperty("data", out var data) && data.TryGetProperty("event_id", out var eventId))
                    {
                        return eventId.GetString();
                    }
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[Tracelytics SDK Exception Report Failed] {ex.Message}");
            }

            return null;
        }
    }
}
