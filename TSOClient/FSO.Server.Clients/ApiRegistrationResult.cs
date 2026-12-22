namespace FSO.Server.Clients
{
    public class ApiRegistrationResult
    {
        /// <summary>
        /// The server could not be reached, or did not respond with something we understand.
        /// </summary>
        public const string ConnectionFailed = "connection_failed";

        /// <summary>
        /// Reason for failure, as provided by the server (eg. "user_exists"). Null if the request succeeded.
        /// </summary>
        public string Error { get; }
        public bool Success => Error == null;

        public ApiRegistrationResult(string error)
        {
            Error = error;
        }
    }
}
