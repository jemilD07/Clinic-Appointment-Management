using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Text.Json;
using StackExchange.Redis;

namespace MVC.Services
{
    public class RedisService
    {

        private readonly IDatabase _redisDb;

        public RedisService(IDatabase redisDb)
        {
            _redisDb = redisDb;
        }

        // ✅ BASIC GET
        public async Task<string> Get(string key)
        {
            return await _redisDb.StringGetAsync(key);
        }

        // ✅ GENERIC GET
        public async Task<T> GetAsync<T>(string key)
        {
            var data = await _redisDb.StringGetAsync(key);

            if (data.IsNullOrEmpty)
                return default;

            return JsonSerializer.Deserialize<T>(data);
        }

        // ✅ GENERIC SET
        public async Task SetAsync<T>(string key, T value, int minutes = 5)
        {
            var json = JsonSerializer.Serialize(value);
            await _redisDb.StringSetAsync(key, json, TimeSpan.FromMinutes(minutes));
        }

        // ✅ REMOVE CACHE (MOST IMPORTANT)
        public async Task RemoveAsync(string key)
        {
            await _redisDb.KeyDeleteAsync(key);
        }

        // OPTIONAL: counter
        public async Task<long> Increment(string key)
        {
            return await _redisDb.StringIncrementAsync(key);
        }
    }
}