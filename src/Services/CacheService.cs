using System;
using System.Collections.Concurrent;

namespace codecrafters_redis.src.Services
{
    public class CacheService
    {
        // Singleton pattern avec thread safety
        private static readonly Lazy<CacheService> _instance = new Lazy<CacheService>(() => new CacheService());
        public static CacheService Instance => _instance.Value;

        // Dictionary thread-safe pour le cache
        private readonly ConcurrentDictionary<string, CacheItem> _cache;

        // Constructeur privé pour singleton
        private CacheService()
        {
            _cache = new ConcurrentDictionary<string, CacheItem>();
            Console.WriteLine("[DEBUG] CacheService singleton created");
        }

        public string Get(string key)
        {
            Console.WriteLine($"[DEBUG] CacheService.Get('{key}') - Store has {_cache.Count} keys");

            if (_cache.TryGetValue(key, out var item))
            {
                // Vérifier l'expiration
                if (item.ExpiresAt.HasValue && DateTime.UtcNow > item.ExpiresAt.Value)
                {
                    Console.WriteLine($"[DEBUG] Key '{key}' expired, removing");
                    _cache.TryRemove(key, out _);
                    return null;
                }

                Console.WriteLine($"[DEBUG] Key '{key}' found: '{item.Value}'");
                return item.Value;
            }

            Console.WriteLine($"[DEBUG] Key '{key}' not found");
            return null;
        }

        public void Set(string key, string value, int? expiryMilliseconds = null)
        {
            DateTime? expiresAt = null;
            if (expiryMilliseconds.HasValue)
            {
                expiresAt = DateTime.UtcNow.AddMilliseconds(expiryMilliseconds.Value);
            }

            var item = new CacheItem(value, expiresAt);
            _cache.AddOrUpdate(key, item, (k, v) => item);

            Console.WriteLine($"[DEBUG] CacheService.Set('{key}', '{value}') - Store now has {_cache.Count} keys");

            if (expiryMilliseconds.HasValue)
            {
                Console.WriteLine($"[DEBUG] Key '{key}' expires in {expiryMilliseconds}ms");
            }
        }

        public bool ContainsKey(string key)
        {
            return _cache.ContainsKey(key);
        }

        public int Count => _cache.Count;

        public IEnumerable<string> GetAllKeys()
        {
            return _cache.Keys;
        }

        public void Clear()
        {
            _cache.Clear();
            Console.WriteLine("[DEBUG] CacheService cleared");
        }

        private class CacheItem
        {
            public string Value { get; }
            public DateTime? ExpiresAt { get; }

            public CacheItem(string value, DateTime? expiresAt = null)
            {
                Value = value;
                ExpiresAt = expiresAt;
            }
        }
    }
}