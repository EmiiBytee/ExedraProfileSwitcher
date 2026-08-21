namespace ExedraProfileSwitcher.Models
{
    public sealed class ProfileSwitchResult
    {
        public bool Success { get; }

        public bool CreatedNewProfile { get; }

        public string Message { get; }

        public ProfileSwitchResult(
            bool success,
            bool createdNewProfile,
            string message)
        {
            Success = success;
            CreatedNewProfile = createdNewProfile;
            Message = message;
        }
    }
}