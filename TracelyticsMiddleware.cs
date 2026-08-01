using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace Tracelytics.DotNet
{
    public class TracelyticsMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly TracelyticsClient _client;

        public TracelyticsMiddleware(RequestDelegate next, TracelyticsClient client)
        {
            _next = next;
            _client = client;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await _next(context);
            }
            catch (Exception ex)
            {
                var reqContext = new Dictionary<string, object>
                {
                    { "url", $"{context.Request.Scheme}://{context.Request.Host}{context.Request.Path}" },
                    { "method", context.Request.Method },
                    { "ip", context.Connection.RemoteIpAddress?.ToString() ?? "unknown" }
                };

                await _client.CaptureExceptionAsync(ex, reqContext);
                throw; // Re-throw to allow ASP.NET Core exception page / handler
            }
        }
    }
}
