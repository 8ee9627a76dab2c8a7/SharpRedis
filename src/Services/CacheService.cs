using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Caching;
using System.Text;
using System.Threading.Tasks;

namespace codecrafters_redis.src.Services
{
    public class CacheService
    {
        private readonly MemoryCache _cache;

        public CacheService()
        {
            _cache = MemoryCache.Default;
        }

        public string Get(string key)
        {
            if (_cache.Contains(key) && _cache[key] is string value)
            {
                return value;
            }

            return null;
        }

        public void Set(string key, string value, int? expiryMilliseconds = null)
        {
            var cacheItemPolicy = new CacheItemPolicy();

            if (expiryMilliseconds.HasValue)
            {
                cacheItemPolicy.AbsoluteExpiration = DateTimeOffset.Now.AddMilliseconds(expiryMilliseconds.Value);
            }
            else
            {
                cacheItemPolicy.AbsoluteExpiration = DateTimeOffset.MaxValue;
            }

            _cache.Set(key, value, cacheItemPolicy);
        }
    }
}
