namespace Div.Common.Localization;

/// <summary>
/// Centralized error codes for localization across all services
/// </summary>
public static class ErrorCodes
{
    // Common errors
    public const string UnknownError = "ERROR_UNKNOWN";
    public const string ValidationFailed = "ERROR_VALIDATION_FAILED";
    public const string Unauthorized = "ERROR_UNAUTHORIZED";
    public const string Forbidden = "ERROR_FORBIDDEN";
    public const string NotFound = "ERROR_NOT_FOUND";
    public const string Conflict = "ERROR_CONFLICT";
    public const string BadRequest = "ERROR_BAD_REQUEST";
    public const string InternalServerError = "ERROR_INTERNAL_SERVER";
    public const string OperationCancelled = "ERROR_OPERATION_CANCELLED";
    public const string InvalidUserId = "ERROR_INVALID_USER_ID";

    // User/Identity errors
    public const string UserNotFound = "ERROR_USER_NOT_FOUND";
    public const string UserAlreadyExists = "ERROR_USER_ALREADY_EXISTS";
    public const string InvalidCredentials = "ERROR_INVALID_CREDENTIALS";
    public const string InvalidRole = "ERROR_INVALID_ROLE";
    public const string EmailAlreadyExists = "ERROR_EMAIL_ALREADY_EXISTS";
    public const string InvalidVerificationCode = "ERROR_INVALID_VERIFICATION_CODE";
    public const string VerificationCodeExpired = "ERROR_VERIFICATION_CODE_EXPIRED";

    // File errors
    public const string FileNotFound = "ERROR_FILE_NOT_FOUND";
    public const string FileUploadFailed = "ERROR_FILE_UPLOAD_FAILED";
    public const string FileAccessDenied = "ERROR_FILE_ACCESS_DENIED";
    public const string InvalidFileFormat = "ERROR_INVALID_FILE_FORMAT";
    public const string FileTooLarge = "ERROR_FILE_TOO_LARGE";
    public const string OcrFailed = "ERROR_OCR_FAILED";
    public const string TextExtractionFailed = "ERROR_TEXT_EXTRACTION_FAILED";
    public const string InvalidFile = "ERROR_INVALID_FILE";
    public const string InvalidFilename = "ERROR_INVALID_FILENAME";
    public const string InvalidStream = "ERROR_INVALID_STREAM";
    public const string NoTextExtracted = "ERROR_NO_TEXT_EXTRACTED";
    public const string ExtractionCancelled = "ERROR_EXTRACTION_CANCELLED";
    public const string UnsupportedFormat = "ERROR_UNSUPPORTED_FORMAT";
    public const string OcrProcessingError = "ERROR_OCR_PROCESSING_ERROR";
    public const string ExtractionError = "ERROR_EXTRACTION_ERROR";
    public const string UploadCancelled = "ERROR_UPLOAD_CANCELLED";
    public const string StorageError = "ERROR_STORAGE_ERROR";
    public const string UploadError = "ERROR_UPLOAD_ERROR";
    public const string DownloadCancelled = "ERROR_DOWNLOAD_CANCELLED";
    public const string DownloadError = "ERROR_DOWNLOAD_ERROR";
    public const string DeleteCancelled = "ERROR_DELETE_CANCELLED";
    public const string DeleteError = "ERROR_DELETE_ERROR";
    public const string MetadataError = "ERROR_METADATA_ERROR";
    public const string GetAllError = "ERROR_GET_ALL_ERROR";
    public const string RequestCancelled = "ERROR_REQUEST_CANCELLED";
    public const string PdfProcessingError = "ERROR_PDF_PROCESSING_ERROR";
    public const string NetworkError = "ERROR_NETWORK_ERROR";
    public const string IoError = "ERROR_IO_ERROR";
    public const string InvalidArgument = "ERROR_INVALID_ARGUMENT";
    public const string TimeoutError = "ERROR_TIMEOUT_ERROR";
    public const string InternalError = "ERROR_INTERNAL_ERROR";
    public const string InvalidUser = "ERROR_INVALID_USER";

    // Notification errors
    public const string NotificationSendFailed = "ERROR_NOTIFICATION_SEND_FAILED";
    public const string TelegramLinkGenerationFailed = "ERROR_TELEGRAM_LINK_GENERATION_FAILED";
    public const string TelegramUserNotFound = "ERROR_TELEGRAM_USER_NOT_FOUND";
    public const string UserAlreadyLinked = "ERROR_USER_ALREADY_LINKED";
    public const string LinkGenerationFailed = "ERROR_LINK_GENERATION_FAILED";
    public const string TelegramProcessingFailed = "ERROR_TELEGRAM_PROCESSING_FAILED";

    // Token/Authentication errors
    public const string InvalidToken = "ERROR_INVALID_TOKEN";

    // Keycloak/Identity Service errors
    public const string RoleNotFound = "ERROR_ROLE_NOT_FOUND";
    public const string RoleDeserializationError = "ERROR_ROLE_DESERIALIZATION";
    public const string UserCreationFailed = "ERROR_USER_CREATION_FAILED";
    public const string DeserializationError = "ERROR_DESERIALIZATION";
    public const string GetRoleError = "ERROR_GET_ROLE";
    public const string UserFetchFailed = "ERROR_USER_FETCH_FAILED";
    public const string UserUpdateFailed = "ERROR_USER_UPDATE_FAILED";
    public const string UserDeletionFailed = "ERROR_USER_DELETION_FAILED";
    public const string RoleAssignmentFailed = "ERROR_ROLE_ASSIGNMENT_FAILED";
    public const string UserRegistrationFailed = "ERROR_USER_REGISTRATION_FAILED";
    public const string VerificationAlreadySent = "ERROR_VERIFICATION_ALREADY_SENT";
    public const string CodeSendFailed = "ERROR_CODE_SEND_FAILED";
    public const string CodeNotFound = "ERROR_CODE_NOT_FOUND";
    public const string CodeExpired = "ERROR_CODE_EXPIRED";
    public const string TooManyAttempts = "ERROR_TOO_MANY_ATTEMPTS";
    public const string InvalidCode = "ERROR_INVALID_CODE";
    public const string VerificationFailed = "ERROR_VERIFICATION_FAILED";

    // Password reset errors
    public const string PasswordCannotBeChanged = "ERROR_PASSWORD_CANNOT_BE_CHANGED";
    public const string ResettingPasswordFailed = "ERROR_RESETTING_PASSWORD_FAILED";
    public const string ResetPasswordFailed = "ERROR_RESET_PASSWORD_FAILED";
    public const string MultipleAttemptsToSendResetPasswordEmail = "ERROR_MULTIPLE_ATTEMPTS_TO_SEND_RESET_PASSWORD_EMAIL";
    public const string MultipleAttemptsToUseToken = "ERROR_MULTIPLE_ATTEMPTS_TO_USE_TOKEN";
}
