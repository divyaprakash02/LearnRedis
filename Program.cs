using Hangfire;
using Hangfire.Redis.StackExchange;
using MongoDB.Bson;
using MongoDB.Driver;
using StackExchange.Redis;
using System.Security.Cryptography;
using System.Text.Json;
using static LearnRedis.EmailService;

namespace LearnRedis
{
    internal class Program
    {
        private static ConnectionMultiplexer? _redis;

        private const string ChannelName = "notifications:live";

        static async Task Main(string[] args)
        {
            //7. Redis Pub sub
            await RedisPubSubDemo();


            #region implemented
            
            //6 Hangfire and alternative to bullmq
            //await RedisHangfireMQ();

            //5 Redis as queue
            //await RedisAsQueue();

            //4 RedisHashConcept
            //await RedisHashConcept();

            //3
            //Console.WriteLine("Enter the phone number");
            //var phoneNumber = Convert.ToInt32(Console.ReadLine());
            //await OTPVerification(phoneNumber);

            //2
            //await SiteBanner();

            //local setup
            //1
            //await RedisSetup();

            //await MongoSetup();

            #endregion 
        }

        #region initial setup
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

        #endregion

        #region common function - create connection

        private static async Task<IDatabase> CreateConnection()
        {
            if (_redis == null || !_redis.IsConnected)
            {
                string redisConn = "localhost:6379";
                _redis = await ConnectionMultiplexer.ConnectAsync(redisConn);
            }

            return _redis.GetDatabase();
        }

        private static string CreateRedisKey(string inputString) => $"{inputString}:1001";

        #endregion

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
                Console.WriteLine(String.Join(",", readData));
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

                if (existingOtp.FirstOrDefault() == inputOtp)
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

        #region putting userprofile in redis - production grade

        internal async static Task RedisHashConcept()
        {
            //create connection
            IDatabase database = await CreateConnection();

            //creating object
            var banner = new UserBanner
            {
                UserId = 101,
                Title = "Welcome to Redis Tutorial",
                Url = "https://google.com",
                Clicks = 0,
                IsActive = true
            };

            //create redis key
            var redisKey = CreateRedisKey($"{banner.UserId}-{banner.Title}");

            //set data in redis
            await SetHashData(redisKey, banner, database);

            //get hash data from redis
            await GetHashData(redisKey, database);

        }

        private static async Task SetHashData(string redisKey, UserBanner userBanner, IDatabase database)
        {
            //var userBannerHashEntry = userBanner.GetType()
            //                                    .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            //                                    .Where(p => p.GetValue(userBanner) != null)
            //                                    .Select(p => new HashEntry(p.Name, p.GetValue(userBanner)!.ToString()))
            //                                    .ToArray();

            //await database.HashSetAsync(redisKey, userBannerHashEntry);

            //or
            var userBannerHashEntry = new HashEntry[]
            {
                new HashEntry("UserId", userBanner.UserId),
                new HashEntry("Title", userBanner.Title),
                new HashEntry("Url", userBanner.Url),
                new HashEntry("Clicks", userBanner.Clicks),
                new HashEntry("IsActive", userBanner.IsActive)
            };

            await database.HashSetAsync(redisKey, userBannerHashEntry);
        }

        private static async Task GetHashData(string redisKey, IDatabase database)
        {
            bool isExisting = false;

            //READ SINGLE FIELD: Fetch only one property
            Console.WriteLine("reading one object");

            var resObjTitle = await database.HashGetAsync(redisKey, nameof(UserBanner.Title));
            var resObjClicks = await database.HashGetAsync(redisKey, nameof(UserBanner.Clicks));

            Console.WriteLine($"Result obj value - {resObjTitle} - and initial clicks - {resObjClicks}.");

            //UPDATE / MODIFY: Update a field & atomically increment a number

            await database.HashSetAsync(redisKey, nameof(UserBanner.Title), "I have completed my Redis Tutorial");
            await database.HashSetAsync(redisKey, nameof(UserBanner.Clicks), "1");


            var resObjTitleUpdated = await database.HashGetAsync(redisKey, nameof(UserBanner.Title));
            var resObjClicksUpdated = await database.HashGetAsync(redisKey, nameof(UserBanner.Clicks));

            Console.WriteLine($"Result obj value after updates - {resObjTitleUpdated} - and initial clicks - {resObjClicksUpdated}.");


            // CHECK EXISTENCE: Check if a specific field exists inside the hash

            isExisting = await database.HashExistsAsync(redisKey, nameof(UserBanner.Url));
            //isExisting = await database.HashExistsAsync(redisKey, nameof(UserBanner.test));

            if (isExisting)
            {
                Console.WriteLine($"object Url exists in redis and it has the value - {isExisting}");
            }
            else
            {
                Console.WriteLine($"object Url doesnot exists in redis and it has the value - {isExisting}");
            }

            //Read all items
            var allEntries = await database.HashGetAllAsync(redisKey);

            var allEntryDict = allEntries.ToDictionary();

            UserBanner newBanner = new UserBanner
            {
                UserId = allEntryDict.TryGetValue(nameof(UserBanner.UserId), out var userId) ? (int)userId : 0,
                Title = allEntryDict.TryGetValue(nameof(UserBanner.Title), out var title) ? (string?)title ?? "" : "",
                Url = allEntryDict.TryGetValue(nameof(UserBanner.Url), out var url) ? (string?)url ?? "" : "",
                Clicks = allEntryDict.TryGetValue(nameof(UserBanner.Clicks), out var clicks) ? (int)clicks : 0,
                IsActive = allEntryDict.TryGetValue(nameof(UserBanner.IsActive), out var isActive) && (bool)isActive
            };

            Console.WriteLine($"Reading all values - {newBanner.UserId} - {newBanner.Title} - {newBanner.Url} - {newBanner.Clicks} - {newBanner.IsActive}");

            //Delete single field

            await database.HashDeleteAsync(redisKey, nameof(UserBanner.Url));

            if (await database.HashExistsAsync(redisKey, nameof(UserBanner.Url)))
            {
                Console.WriteLine("Field still exists");
            }
            else
            {
                Console.WriteLine("Filed deleted");
            }

            //delete all fields

            await database.KeyDeleteAsync(redisKey);

            if (await database.KeyExistsAsync(redisKey))
            {
                Console.WriteLine("Fields still exist");
            }
            else
            {
                Console.WriteLine("Key deleted - all fields get deleted");
            }
        }

        public class UserBanner
        {
            public int UserId { get; set; }
            public string Title { get; set; }
            public string Url { get; set; }
            public int Clicks { get; set; }
            public bool IsActive { get; set; }

            //public int test { get; set; }
        }
        #endregion

        #region using redis as queue

        internal static async Task RedisAsQueue()
        {
            try
            {
                IDatabase database = await CreateConnection();

                string redisKey = CreateRedisKey("RedisAsQueue");

                await EnqueueRedisList(redisKey, database);

                await DequeueRedisList(redisKey, database);
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.Message);
            }
        }

        private static async Task EnqueueRedisList(string redisKey, IDatabase database)
        {
            Console.WriteLine("RedisAsQueue - EnqueueRedisList.");

            var emailJob1 = new EmailJob(
                userId: 101,
                To: "divya.prakash@gmail.com",
                From: "prakash.divya@gmail.com",
                emailContent: "This is a test email 1"
            );

            var emailJob2 = new EmailJob(
                userId: 102,
                To: "divya.prakash@gmail.com",
                From: "prakash.divya@gmail.com",
                emailContent: "This is a test email 2"
            );

            //will use json this time

            RedisValue[] jobs =
            {
                JsonSerializer.Serialize(emailJob1),
                JsonSerializer.Serialize(emailJob2),
            };
            Console.WriteLine("");
            foreach (var item in jobs)
            {
                Console.WriteLine(String.Join(",", item));
            }

            var queueLength = await database.ListLeftPushAsync(redisKey, jobs);
            Console.WriteLine("");
            Console.WriteLine($"New jobs have been inserted - {queueLength}");
        }

        private static async Task DequeueRedisList(string redisKey, IDatabase database)
        {
            Console.WriteLine("");
            Console.WriteLine("RedisAsQueue - DequeueRedisList.");
            Console.WriteLine("");

            RedisValue resp;
            //while ((resp = await database.ListRightPopAsync(redisKey)).HasValue)//101.102
            //{
            //    var deserializeData = JsonSerializer.Deserialize<EmailJob>(resp.ToString());
            //    Console.WriteLine($"Result - {String.Join(",", deserializeData)}");
            //}

            while ((resp = await database.ListLeftPopAsync(redisKey)).HasValue)//102,101
            {
                var deserializeData = JsonSerializer.Deserialize<EmailJob>(resp.ToString());
                Console.WriteLine($"Result - {String.Join(",", deserializeData)}");
            }

            Console.WriteLine("\nQueue is now empty.");
        }

        private record EmailJob(int userId, string To, string From, string emailContent);


        #endregion

        #region queuing system

        internal static async Task RedisHangfireMQ()
        {
            string redisKey = CreateRedisKey("RedisHangfireMQ");

            await CreateConnection();

            //connecting hangfire
            GlobalConfiguration.Configuration
                                .UseSimpleAssemblyNameTypeSerializer()
                                .UseRecommendedSerializerSettings()
                                .UseRedisStorage(_redis, new RedisStorageOptions
                                {
                                    Prefix = "hangfire:"
                                });

            // Override default 10 retries globally to 3 retries for all jobs
            GlobalJobFilters.Filters.Add(new AutomaticRetryAttribute
            {
                Attempts = 3,
                DelaysInSeconds = new[] { 10, 30, 60 }
            });

            //start the hangfire background worker erver
            using var server = new BackgroundJobServer();
            Console.WriteLine("Hangfire Worker Server started...");

            EmailJobs jobData = new EmailJobs(
                                    userId: 101,
                                    To: "divya.prakash@gmail.com",
                                    From: "prakash.divya@gmail.com",
                                    emailContent: "Hello from Hangfire + Redis!"
                                );

            //Fire-and-Forget Job (runs immediately in the background)
            var jobId = BackgroundJob.Enqueue<EmailService>(service => service.SendEmailAsync(jobData));
            
            Console.WriteLine($"Enqueued immediate job: {jobId}");//6d1e0f71-ae07-40db-9fa4-17db719ca0a3

            // Delayed Job (runs after 10 seconds)
            string delayedJobId = BackgroundJob.Schedule<EmailService>(
                service => service.SendEmailAsync(jobData),
                TimeSpan.FromSeconds(10)
            );
            Console.WriteLine($"Scheduled delayed job: {delayedJobId}");

            // Recurring Job (Cron schedule - runs every minute)
            RecurringJob.AddOrUpdate<EmailService>(
                "daily-cleanup-job",
                service => service.SendEmailAsync(jobData),
                Cron.Minutely
            );

            Console.WriteLine("Press Enter to exit...");
            Console.ReadLine();

        }



        #endregion

        #region RedisPubSub
        public record NotificationMessage(string Type, string Message, DateTime SentAt);

        internal async static Task RedisPubSubDemo()
        {
            using var redis = await ConnectionMultiplexer.ConnectAsync("localhost:6379");

            //create channel
            var redisChannel = RedisChannel.Literal(ChannelName);

            //Get the ISubscriber interface
            ISubscriber subscriber = redis.GetSubscriber();

            //Subscribe before publishing
            await subscriber.SubscribeAsync(redisChannel, (channel, message) =>
            {
                var data = JsonSerializer.Deserialize<NotificationMessage>(message!);
                Console.WriteLine($"[Subscriber Received] Channel: {channel} | {data?.Type}: {data?.Message} ({data?.SentAt:T}");
            });

            Console.WriteLine($"Subscribed to '{ChannelName}'. Publishing messages...\n");

            //PUBLISH: Broadcast messages to all active subscribers
            var message = new NotificationMessage("BannerUpdate", "New Year Sale Banner is live!", DateTime.Now);
            var serializeMessage = JsonSerializer.Serialize(message);

            var receiversCount = await subscriber.PublishAsync(redisChannel, serializeMessage);

            Console.WriteLine($"[Publisher] Sent message to {receiversCount} active subscriber(s).");

            await Task.Delay(500);

            //PATTERN SUBSCRIBE : Listen to multiple channels using wildcards (*)
            await subscriber.SubscribeAsync(RedisChannel.Pattern("notifications:*"), (channel, message) =>
            {
                Console.WriteLine($"[Wildcard Listener] Caught event on '{channel}': {message}");
            });

            await subscriber.PublishAsync(RedisChannel.Literal("notifications:alerts"), "Server CPU hit 85%");
            await Task.Delay(500);

            //UNSUBSCRIBE: Stop listening when done
            await subscriber.UnsubscribeAsync(redisChannel);
            
            Console.WriteLine("\nUnsubscribed. Press Enter to exit...");

        }

        #endregion
    }


    #region hangfire
    // Worker service class whose methods Hangfire executes
    public class EmailService
    {
        public record EmailJobs(int userId, string To, string From, string emailContent);
       
        public async Task SendEmailAsync(EmailJobs job)
        {
            await Task.Delay(500); // Simulate sending email
            Console.WriteLine($"[Executed at {DateTime.Now:T}] Sent email to {job.To}: {job.emailContent}");
        }
    }

    #endregion
}