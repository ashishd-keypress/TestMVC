using System.Collections.Concurrent;
using System.Data;
using System.Reflection;
using System.Security.Claims;
using System.Threading.Channels;

namespace Utility
{
    public static class Helper
    {
        private sealed record LogEntry(string TargetDir, string FilePath, string Content);

        private sealed class CachedProperty
        {
            public required PropertyInfo Property { get; init; }
            public required Type TargetType { get; init; }
            public required bool IsEnum { get; init; }
        }

        private static readonly ConcurrentDictionary<Type, Dictionary<string, CachedProperty>> _propertyCache = new();
        private static readonly ConcurrentDictionary<string, byte> _createdDirs = new(StringComparer.OrdinalIgnoreCase);
        private static readonly string _baseLogDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Logs");
        private static readonly Channel<LogEntry> _logChannel = CreateLogChannel();

        // Unique per-process token so cookies from previous app runs are invalidated on restart.
        public static readonly string ServerBootId = Guid.NewGuid().ToString("N");

        private static Channel<LogEntry> CreateLogChannel()
        {
            var channel = Channel.CreateBounded<LogEntry>(new BoundedChannelOptions(2048)
            {
                SingleReader = true,
                SingleWriter = false,
                FullMode = BoundedChannelFullMode.DropOldest
            });

            _ = Task.Run(async () =>
            {
                await foreach (var entry in channel.Reader.ReadAllAsync().ConfigureAwait(false))
                {
                    try
                    {
                        if (!_createdDirs.ContainsKey(entry.TargetDir))
                        {
                            Directory.CreateDirectory(entry.TargetDir);
                            _createdDirs.TryAdd(entry.TargetDir, 1);
                        }
                        await File.AppendAllTextAsync(entry.FilePath, entry.Content).ConfigureAwait(false);
                    }
                    catch
                    {
                        // Silently prevent logging failures from breaking background consumer
                    }
                }
            });

            return channel;
        }

        /// <summary>
        /// Retrieves the logged in UserId integer from ClaimsPrincipal if authenticated.
        /// </summary>
        public static int? GetUserId(this ClaimsPrincipal? principal)
        {
            if (principal == null) return null;
            var claim = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (int.TryParse(claim, out int uid) && uid > 0)
            {
                return uid;
            }
            return null;
        }

        /// <summary>
        /// Retrieves the user's preferred ThemeMode ("light" or "dark") from ClaimsPrincipal.
        /// </summary>
        public static string GetThemeMode(this ClaimsPrincipal? principal)
        {
            var val = principal?.FindFirst("ThemeMode")?.Value;
            return string.Equals(val, "light", StringComparison.OrdinalIgnoreCase) ? "light" : "dark";
        }

        /// <summary>
        /// Retrieves the user's preferred ColorTheme palette key from ClaimsPrincipal.
        /// </summary>
        public static string GetColorTheme(this ClaimsPrincipal? principal)
        {
            var val = principal?.FindFirst("ColorTheme")?.Value?.Trim().ToLowerInvariant();
            return val is "indigo" or "emerald" or "violet" or "amber" or "rose" or "cyan" or "teal" or "slate" ? val : "indigo";
        }

        /// <summary>
        /// Retrieves the user's preferred Store Name from ClaimsPrincipal.
        /// </summary>
        public static string GetStoreName(this ClaimsPrincipal? principal)
        {
            var val = principal?.FindFirst("StoreName")?.Value?.Trim();
            return string.IsNullOrEmpty(val) ? "SmartCell Mobile Store" : val;
        }

        /// <summary>
        /// Retrieves whether compact display density is enabled for the current user.
        /// </summary>
        public static bool GetCompactMode(this ClaimsPrincipal? principal)
        {
            var val = principal?.FindFirst("CompactMode")?.Value;
            return string.Equals(val, "true", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Retrieves the logged in UserId string from HttpContext if authenticated.
        /// </summary>
        public static string GetIdentityUserId(this Microsoft.AspNetCore.Http.HttpContext? context)
        {
            if (context == null) return string.Empty;
            return GetUserId(context.User)?.ToString() ?? string.Empty;
        }

        /// <summary>
        /// Resolves IP details asynchronous helper matching demo standard.
        /// </summary>
        public static Task<IpInfo> GetIPDetailsByIp(string ip)
        {
            return Task.FromResult(new IpInfo { Ip = ip });
        }

        /// <summary>
        /// Queues a structured log message asynchronously to disk without blocking HTTP responses.
        /// </summary>
        public static void WriteToFile(string message, string relativePath, string fileName, bool isError = false)
        {
            try
            {
                string cleanRelativePath = relativePath.TrimStart('\\', '/');
                string targetDir = Path.Combine(_baseLogDir, cleanRelativePath);
                string safeFileName = string.Join("_", fileName.Split(Path.GetInvalidFileNameChars()));
                string filePath = Path.Combine(targetDir, safeFileName + ".txt");

                _logChannel.Writer.TryWrite(new LogEntry(targetDir, filePath, message + Environment.NewLine));
            }
            catch
            {
                // Silently prevent logging failures from breaking request execution
            }
        }

        /// <summary>
        /// Queues lightweight API audit metadata asynchronously off the request path.
        /// </summary>
        public static void EnqueueApiAuditLog(string relativeFolder, DateTime requestUtc, string endpoint, int? userId, int statusCode, bool success, string? message, string? dbError = null, string? systemError = null)
        {
            var text = $"*******************************************************************{Environment.NewLine}"
                     + $"Request UTC: {requestUtc:yyyy-MM-dd HH:mm:ss.fff} | Endpoint: {endpoint} | UserId: {userId?.ToString() ?? "anon"}{Environment.NewLine}"
                     + $"Response UTC: {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss.fff} | HTTP: {statusCode} | Success: {success} | Message: {message}{Environment.NewLine}"
                     + (string.IsNullOrEmpty(dbError) ? string.Empty : $"DB Error: {dbError}{Environment.NewLine}")
                     + (string.IsNullOrEmpty(systemError) || systemError == "NO SYSTEM ERROR." ? string.Empty : $"System Error: {systemError}{Environment.NewLine}");

            string path = Path.Combine(relativeFolder.TrimStart('\\', '/'), DateTime.UtcNow.ToString("yyyyMMdd"));
            WriteToFile(text, path, DateTime.UtcNow.ToString("hh_00 tt"), !success);
        }

        private static Dictionary<string, CachedProperty> GetCachedProperties(Type type)
        {
            return _propertyCache.GetOrAdd(type, static t =>
            {
                var dict = new Dictionary<string, CachedProperty>(StringComparer.OrdinalIgnoreCase);
                foreach (var p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (!p.CanWrite) continue;
                    var targetType = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
                    dict[p.Name] = new CachedProperty
                    {
                        Property = p,
                        TargetType = targetType,
                        IsEnum = targetType.IsEnum
                    };
                }
                return dict;
            });
        }

        private static (int Ordinal, CachedProperty Prop)[] BuildOrdinalMappings(IDataReader dr, Type type)
        {
            var props = GetCachedProperties(type);
            var mappings = new List<(int Ordinal, CachedProperty Prop)>(dr.FieldCount);
            for (int i = 0; i < dr.FieldCount; i++)
            {
                if (props.TryGetValue(dr.GetName(i), out var cachedProp))
                {
                    mappings.Add((i, cachedProp));
                }
            }
            return mappings.ToArray();
        }

        private static T MapRow<T>(IDataReader dr, (int Ordinal, CachedProperty Prop)[] mappings) where T : new()
        {
            var obj = new T();
            for (int i = 0; i < mappings.Length; i++)
            {
                var (ordinal, cached) = mappings[i];
                if (dr.IsDBNull(ordinal)) continue;

                var val = dr.GetValue(ordinal);
                try
                {
                    if (cached.IsEnum)
                    {
                        cached.Property.SetValue(obj, Enum.ToObject(cached.TargetType, val));
                    }
                    else if (val.GetType() == cached.TargetType)
                    {
                        cached.Property.SetValue(obj, val);
                    }
                    else
                    {
                        cached.Property.SetValue(obj, Convert.ChangeType(val, cached.TargetType));
                    }
                }
                catch
                {
                    // Preserve tolerance for legacy column mismatches
                }
            }
            return obj;
        }

        /// <summary>
        /// Maps an IDataReader / SqlDataReader to a generic List of objects using cached reflection & ordinal lookups.
        /// </summary>
        public static List<T> DataReaderMapToList<T>(this IDataReader dr) where T : new()
        {
            var list = new List<T>();
            if (dr == null) return list;

            var mappings = BuildOrdinalMappings(dr, typeof(T));
            while (dr.Read())
            {
                list.Add(MapRow<T>(dr, mappings));
            }

            return list;
        }

        /// <summary>
        /// Maps the first record of an IDataReader directly to a single object without buffering remaining rows.
        /// </summary>
        public static T? DataReaderMapToSingle<T>(this IDataReader dr) where T : new()
        {
            if (dr == null || !dr.Read()) return default;
            var mappings = BuildOrdinalMappings(dr, typeof(T));
            return MapRow<T>(dr, mappings);
        }
    }

    public class IpInfo
    {
        public string? Ip { get; set; }
    }
}
