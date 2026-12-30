using MongoDB.Bson;
using MongoDB.Driver;
using StackExchange.Redis;
using System.Security.Cryptography;
using System.Threading.Tasks;

namespace LearnRedis
{
    internal class Program
    {
        static async Task Main(string[] args)
        {
            Console.WriteLine("Enter the phone number");
            
            var phoneNumber = Convert.ToInt32(Console.ReadLine());

            //3
            //await OTPVerification(phoneNumber);
            
            //2
            //await SiteBanner();

            //local setup
            //1
            //await RedisSetup();

            //await MongoSetup();
        }

        internal static async Task RedisSetup()
        {
            string redisConnectionString = "localhost:6379";

            Console.WriteLine(redisConnectionString);
            try
            {
                using var redis = await ConnectionMultiplexer.ConnectAsync(redisConnectionString);
                IDatabase database = redis.GetDatabase();

                //ping redis
                var latency = await database.PingAsync();

                //Test write and read
                await database.StringSetAsync("health_check", "OK", TimeSpan.FromMinutes(1));
                string? testRead = await database.StringGetAsync("health_check");

                Console.WriteLine($"[SUCCESS] Redis is running! Ping: {latency.TotalMicroseconds.ToString()} ms | Test Read: {testRead}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[FAILED] Redis is NOT reachable: {ex.Message}");
            }
        }

        internal static async Task MongoSetup()
        {
            string mongoConnString = "mongodb://localhost:27017";
            string mongoDBName = "learn_redis_youtube";

            try
            {

                var settings = MongoClientSettings.FromConnectionString(mongoConnString);
                settings.ServerSelectionTimeout = TimeSpan.FromSeconds(3);

                var client = new MongoClient(settings);
                var db = client.GetDatabase(mongoDBName);

                //ping

                var pingCommand = new BsonDocument("ping", 1);
                await db.RunCommandAsync<BsonDocument>(pingCommand);

                Console.WriteLine($"[SUCCESS] MongoDB is running! Connected to database: '{db}'");

            }
            catch (Exception ex)
            {
                Console.WriteLine($"[FAILED] MongoDB is NOT reachable: {ex.Message}");
            }
        }

        #region SiteBanner
        internal static async Task SiteBanner()
        {
            //creating connection string
            string redisConn = "localhost:6379";
            using var redis = await ConnectionMultiplexer.ConnectAsync(redisConn);

            await SetDetails(redis);

            await GetDetails(redis);

            await DeleteDetails(redis);
        }

        private static async Task SetDetails(ConnectionMultiplexer redisConnection)
        {
            await redisConnection.GetDatabase().SetAddAsync("banner_key", "Welcome to Redis tutorial.");
        }

        private static async Task GetDetails(ConnectionMultiplexer redisConnection)
        {
            var db = redisConnection.GetDatabase();
            if (db.KeyExists("banner_key"))
            {
                var readData = await db.SetMembersAsync("banner_key");
                Console.WriteLine(String.Join(",",readData));
            }
        }

        private static async Task DeleteDetails(ConnectionMultiplexer redisConnection)
        {
            var db = redisConnection.GetDatabase();
            bool isRemoved = false;

            if (db.KeyExists("banner_key"))
                isRemoved = await db.KeyDeleteAsync("banner_key");

            if (isRemoved)
                Console.WriteLine("Key is removed");
            else Console.WriteLine("Key still there is db.");
        }

        #endregion

        #region OTP Generation

        internal static async Task OTPVerification(int phoneNumber)
        {
            //create connection and db
            var redisDatabase = await CreateConnection();
            
            //create otp key
            string otpKey = CreateOTPKey(phoneNumber);

            //create otp
            await CreateOTP(redisDatabase, otpKey);

            //verify otp
            await VerifyOtp(redisDatabase, otpKey);
        }
        
        private static async Task<IDatabase> CreateConnection()
        {
            string redisConn = "localhost:6379";

            var redis = await ConnectionMultiplexer.ConnectAsync(redisConn);

            return redis.GetDatabase();
        }
        
        private static string CreateOTPKey(int phoneNumber) => $"otp:{phoneNumber}";

        private static async Task CreateOTP(IDatabase database, string redisKey)
        {
            int otp = RandomNumberGenerator.GetInt32(100000, 1_000_000);

            Console.WriteLine($"your otp is {otp}");

            //setting in otp in redis

            if (!database.KeyExists(redisKey))
            {
                await database.SetAddAsync(redisKey, otp);
                await database.KeyExpireAsync(redisKey, TimeSpan.FromSeconds(30));
            }
        }

        private static async Task VerifyOtp(IDatabase database, string redisKey)
        {
            RedisValue[] existingOtp; 
            Console.WriteLine("Please enter the otp");
            
            var inputOtp = Console.ReadLine();

            if (database.KeyExists(redisKey))
            {
                 existingOtp = await database.SetMembersAsync(redisKey);

                if(existingOtp.FirstOrDefault() == inputOtp)
                {
                    Console.WriteLine("Otp Successfully verified");
                }
                else
                {
                    Console.WriteLine("Invalid otp.");
                }
            }
            else
            {
                Console.WriteLine("Otp expired.");
            }
        }

        #endregion

        #region 

        #endregion
    }
}