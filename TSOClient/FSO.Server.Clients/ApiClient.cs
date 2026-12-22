using FSO.Common.Utils;
using FSO.Server.Clients.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using RestSharp;

namespace FSO.Server.Clients
{
    public class ApiClient : AbstractHttpClient, IDisposable
    {
        private RestClient client;
        public static string CDNUrl;

        public static string AuthKey;

        public ApiClient(string baseUrl) : base(baseUrl)
        {
            client = Client();
        }

        public async Task GetThumbnailAsync(uint shardID, uint location, Action<byte[]> callback)
        {
            var client = Client();
            var request = new RestRequest($"userapi/city/{shardID}/{location}.png", Method.Get);

            try
            {
                var response = await client.ExecuteAsync(request); // no lambda, returns RestResponse

                GameThread.NextUpdate(_ =>
                {
                    if (response.StatusCode != System.Net.HttpStatusCode.OK)
                        callback(null);
                    else
                        callback(response.RawBytes);
                });
            }
            catch
            {
                GameThread.NextUpdate(_ => callback(null));
            }
        }

        public async Task GetFacadeAsync(uint shardID, uint location, Action<byte[]> callback)
        {
            var client = Client();
            var request = new RestRequest($"userapi/city/{shardID}/{location}.fsof", Method.Get);

            try
            {
                var response = await client.ExecuteAsync(request);

                GameThread.NextUpdate(_ =>
                {
                    if (response.StatusCode != System.Net.HttpStatusCode.OK)
                        callback(null);
                    else
                        callback(response.RawBytes);
                });
            }
            catch
            {
                GameThread.NextUpdate(_ => callback(null));
            }
        }


        public async Task AdminLoginAsync(string username, string password, Action<bool> callback)
        {
            var client = Client();
            var request = new RestRequest("admin/oauth/token", Method.Post);

            request.AddParameter("application/x-www-form-urlencoded",
                $"grant_type=password&username={username}&password={password}",
                ParameterType.RequestBody);

            try
            {
                var response = await client.ExecuteAsync(request);

                bool ok = response.StatusCode == System.Net.HttpStatusCode.OK;

                if (ok)
                {
                    // Deserialize the token
                    dynamic obj = JsonConvert.DeserializeObject(response.Content);
                    AuthKey = obj.access_token;
                }

                // Call back on the game thread
                GameThread.NextUpdate(_ => callback(ok));
            }
            catch
            {
                GameThread.NextUpdate(_ => callback(false));
            }
        }

        public async Task GetWork(Action<int, uint> callback)
        {
            var client = Client();
            var request = new RestRequest("userapi/city/thumbwork.json", Method.Get);
            request.AddHeader("authorization", "bearer " + AuthKey);

            try
            {
                var response = await client.ExecuteAsync(request);
                bool ok = response.StatusCode == System.Net.HttpStatusCode.OK;

                GameThread.NextUpdate(_ =>
                {
                    if (!ok || string.IsNullOrEmpty(response.Content))
                        callback(-1, ok ? 0 : uint.MaxValue);
                    else
                    {
                        dynamic obj = JsonConvert.DeserializeObject(response.Content);
                        callback(Convert.ToInt32(obj.shard_id), Convert.ToUInt32(obj.location));
                    }
                });
            }
            catch
            {
                GameThread.NextUpdate(_ => callback(-1, uint.MaxValue));
            }
        }

        public async Task GetFSOV(uint shardID, uint lotLocation, Action<byte[]> callback)
        {
            var client = Client();
            var request = new RestRequest($"userapi/city/{shardID}/{lotLocation}.fsov", Method.Get);
            request.AddHeader("authorization", "bearer " + AuthKey);

            try
            {
                var response = await client.ExecuteAsync(request);
                bool ok = response.StatusCode == System.Net.HttpStatusCode.OK;
                byte[] dat = response.RawBytes;

                GameThread.NextUpdate(_ =>
                {
                    callback(ok ? dat : null);
                });
            }
            catch
            {
                GameThread.NextUpdate(_ => callback(null));
            }
        }

        public async Task UploadFSOF(uint shardID, uint lotLocation, byte[] data, Action<bool> callback)
        {
            var client = Client();
            var request = new RestRequest($"userapi/city/{shardID}/uploadfacade/{lotLocation}", Method.Post);

            request.AddFile("files", data, $"{lotLocation}.fsof", "application/octet-stream");
            request.AddHeader("authorization", "bearer " + AuthKey);

            try
            {
                var response = await client.ExecuteAsync(request); // returns RestResponse
                bool ok = response.StatusCode == System.Net.HttpStatusCode.OK;
                Console.WriteLine(response.StatusCode);

                GameThread.NextUpdate(_ => callback(ok));
            }
            catch
            {
                GameThread.NextUpdate(_ => callback(false));
            }
        }

        public async Task UploadThumb(uint shardID, uint lotLocation, byte[] data, Action<bool> callback)
        {
            var client = Client();
            var request = new RestRequest($"userapi/city/{shardID}/uploadthumb/{lotLocation}", Method.Post);

            request.AddFile("files", data, $"{lotLocation}.png", "application/octet-stream");
            request.AddHeader("authorization", "bearer " + AuthKey);

            try
            {
                var response = await client.ExecuteAsync(request); // returns RestResponse
                bool ok = response.StatusCode == System.Net.HttpStatusCode.OK;
                Console.WriteLine(response.StatusCode);

                GameThread.NextUpdate(_ => callback(ok));
            }
            catch
            {
                GameThread.NextUpdate(_ => callback(false));
            }
        }

        public async Task GetLotList(uint shardID, Action<uint[]> callback)
        {
            var client = Client();
            var request = new RestRequest($"userapi/city/{shardID}/city.json", Method.Get);

            try
            {
                var response = await client.ExecuteAsync(request); // returns RestResponse

                GameThread.NextUpdate(_ =>
                {
                    if (response.StatusCode != System.Net.HttpStatusCode.OK || string.IsNullOrEmpty(response.Content))
                    {
                        callback(null);
                    }
                    else
                    {
                        dynamic obj = JsonConvert.DeserializeObject(response.Content);
                        Newtonsoft.Json.Linq.JArray data = obj.reservedLots;
                        uint[] result = data.Select(y => Convert.ToUInt32(y)).ToArray();
                        callback(result);
                    }
                });
            }
            catch
            {
                GameThread.NextUpdate(_ => callback(null));
            }
        }

        public async Task GetUpdateList(Action<ApiUpdate[]> callback)
        {
            var client = Client();
            var request = new RestRequest("userapi/update", Method.Get);

            try
            {
                var response = await client.ExecuteAsync(request); // returns RestResponse

                GameThread.NextUpdate(_ =>
                {
                    if (response.StatusCode != System.Net.HttpStatusCode.OK || string.IsNullOrEmpty(response.Content))
                    {
                        callback(null);
                    }
                    else
                    {
                        var obj = JsonConvert.DeserializeObject<ApiUpdate[]>(response.Content);
                        callback(obj);
                    }
                });
            }
            catch
            {
                GameThread.NextUpdate(_ => callback(null));
            }
        }

        public async Task GetUpdateList(string branchName, Action<ApiUpdate[]> callback)
        {
            var client = Client();
            var request = new RestRequest($"userapi/updates/{branchName}", Method.Get);

            try
            {
                var response = await client.ExecuteAsync(request); // returns RestResponse

                GameThread.NextUpdate(_ =>
                {
                    if (response.StatusCode != System.Net.HttpStatusCode.OK || string.IsNullOrEmpty(response.Content))
                    {
                        callback(null);
                    }
                    else
                    {
                        var obj = JsonConvert.DeserializeObject<ApiUpdate[]>(response.Content);
                        callback(obj);
                    }
                });
            }
            catch
            {
                GameThread.NextUpdate(_ => callback(null));
            }
        }

        public async Task<ApiStatus> GetStatus()
        {
            var client = Client();
            var request = new RestRequest($"userapi/status.json", Method.Get)
            {
                Timeout = TimeSpan.FromSeconds(2)
            };

            try
            {
                RestResponse response = await client.ExecuteAsync(request);

                if (response.StatusCode != System.Net.HttpStatusCode.OK || string.IsNullOrEmpty(response.Content))
                {
                    return null;
                }
                else
                {
                    var obj = JsonConvert.DeserializeObject<ApiStatus>(response.Content);
                    return obj;
                }
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Creates a new user. Fails with "missing_confirmation_token" if the server requires email verification,
        /// in which case RequestRegistrationToken and RegisterWithToken should be used instead.
        /// </summary>
        public Task Register(string username, string email, string password, string key, Action<ApiRegistrationResult> callback)
        {
            var request = new RestRequest("userapi/registration", Method.Post)
                .AddParameter("username", username)
                .AddParameter("email", email)
                .AddParameter("password", password)
                .AddParameter("key", key);

            return ExecuteRegistration(request, callback);
        }

        /// <summary>
        /// Asks the server to email a registration token to the given address.
        /// </summary>
        /// <param name="confirmationUrl">Included in the email, with %token% replaced by the token.</param>
        public Task RequestRegistrationToken(string email, string confirmationUrl, Action<ApiRegistrationResult> callback)
        {
            var request = new RestRequest("userapi/registration/request", Method.Post)
                .AddParameter("email", email)
                .AddParameter("confirmation_url", confirmationUrl);

            return ExecuteRegistration(request, callback);
        }

        /// <summary>
        /// Creates a new user, using a token that was emailed to them.
        /// </summary>
        public Task RegisterWithToken(string username, string password, string key, string token, Action<ApiRegistrationResult> callback)
        {
            var request = new RestRequest("userapi/registration/confirm", Method.Post)
                .AddParameter("username", username)
                .AddParameter("password", password)
                .AddParameter("key", key)
                .AddParameter("token", token);

            return ExecuteRegistration(request, callback);
        }

        private async Task ExecuteRegistration(RestRequest request, Action<ApiRegistrationResult> callback)
        {
            string error;
            request.Timeout = TimeSpan.FromSeconds(30);

            try
            {
                var response = await Client().ExecuteAsync(request);

                error = response.StatusCode == System.Net.HttpStatusCode.OK
                    ? GetRegistrationError(JObject.Parse(response.Content))
                    : ApiRegistrationResult.ConnectionFailed;
            }
            catch
            {
                error = ApiRegistrationResult.ConnectionFailed;
            }

            GameThread.NextUpdate(_ => callback(new ApiRegistrationResult(error)));
        }

        /// <summary>
        /// The registration api always responds with 200 OK. Failures have an "error" (and usually a description),
        /// token requests have a "status", and a created user is returned directly.
        /// </summary>
        private static string GetRegistrationError(JObject response)
        {
            var error = (string)response["error"];
            if (error != null) return (string)response["error_description"] ?? error;

            var status = (string)response["status"];
            if (status != null) return status == "success" ? null : status;

            return response["user_id"] != null ? null : ApiRegistrationResult.ConnectionFailed;
        }

        public void Dispose()
        {
            client.Dispose();
        }
    }
}
