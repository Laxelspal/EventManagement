namespace EventManagement.Infrastructure.Persistence;

public static class PersistenceConstants
{
    public const string DefaultConnectionStringName = "DefaultConnection";
    public const string SoftDeleteFilter = "[IsDeleted] = 0";
    public const string UniqueConstraintFailedMarker = "UNIQUE constraint failed";
    public const string ForeignKeyConstraintFailedMarker = "FOREIGN KEY constraint failed";

    public const string DuplicateEmailErrorCode = "DuplicateEmail";
    public const string DuplicateUserNameErrorCode = "DuplicateUserName";

    public static class Tables
    {
        public const string Events = "Events";
        public const string Categories = "Categories";
        public const string Users = "Users";
        public const string Registrations = "Registrations";
        public const string Payments = "Payments";
        public const string Attendances = "Attendances";
        public const string Notifications = "Notifications";
    }
}
