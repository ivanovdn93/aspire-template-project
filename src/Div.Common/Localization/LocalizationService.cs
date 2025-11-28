using Microsoft.Extensions.Localization;
using System.Globalization;
using Div.Common.Resources;

namespace Div.Common.Localization;

/// <summary>
/// Localization service implementation using IStringLocalizer
/// </summary>
public sealed class LocalizationService : ILocalizationService
{
    private readonly IStringLocalizer _localizer;

    public LocalizationService(IStringLocalizer<SharedResources> localizer)
    {
        _localizer = localizer;
    }

    public string GetErrorMessage(string errorCode)
    {
        var localizedString = _localizer[errorCode];
        return localizedString.ResourceNotFound ? errorCode : localizedString.Value;
    }

    public string GetErrorMessage(string errorCode, params object[] args)
    {
        var localizedString = _localizer[errorCode, args];
        return localizedString.ResourceNotFound ? errorCode : localizedString.Value;
    }

    public string GetString(string key)
    {
        var localizedString = _localizer[key];
        return localizedString.ResourceNotFound ? key : localizedString.Value;
    }

    public string GetString(string key, params object[] args)
    {
        var localizedString = _localizer[key, args];
        return localizedString.ResourceNotFound ? key : localizedString.Value;
    }

    public string GetCurrentCulture()
    {
        return CultureInfo.CurrentCulture.Name;
    }
}
