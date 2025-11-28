namespace Div.Common.Localization;

/// <summary>
/// Service for retrieving localized messages
/// </summary>
public interface ILocalizationService
{
    string GetErrorMessage(string errorCode);

    string GetErrorMessage(string errorCode, params object[] args);

    string GetString(string key);

    string GetString(string key, params object[] args);

    string GetCurrentCulture();
}
