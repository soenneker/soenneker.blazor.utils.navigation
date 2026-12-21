using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using Microsoft.AspNetCore.WebUtilities;
using Soenneker.Blazor.Utils.Navigation.Abstract;
using Soenneker.Blazor.Utils.Navigation.Dtos;
using Soenneker.Blazor.Utils.Navigation.Enums;
using Soenneker.Extensions.String;

namespace Soenneker.Blazor.Utils.Navigation;

/// <inheritdoc cref="INavigationUtil"/>
public sealed class NavigationUtil : INavigationUtil
{
    private const int _minHistorySize = 256;
    private const int _additionalHistorySize = 64;
    private readonly NavigationManager _navigationManager;
    private readonly List<string> _history;
    private Uri? _currentUri;
    private Uri? _applicationBase;

    public NavigationUtil(NavigationManager navigationManager)
    {
        _navigationManager = navigationManager ?? throw new ArgumentNullException(nameof(navigationManager));
        _history = new List<string>(5)
        {
            _navigationManager.Uri
        };

        _navigationManager.LocationChanged += OnLocationChanged;
    }

    public void NavigateTo(string uri, bool forceLoad = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(uri);
        _navigationManager.NavigateTo(uri, forceLoad);
    }

    public void NavigateTo(string uri, IDictionary<string, string> queryString, bool forceLoad = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(uri);
        ArgumentNullException.ThrowIfNull(queryString);

        foreach (KeyValuePair<string, string> pair in queryString)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(pair.Key);
        }

        _navigationManager.NavigateTo(QueryHelpers.AddQueryString(uri, queryString!), forceLoad);
    }

    public bool CanNavigateBack => _history.Count >= 2;

    public void NavigateBack()
    {
        if (!CanNavigateBack)
            return;

        string backPageUrl = _history[^2];

        _history.RemoveRange(_history.Count - 2, 2);
        _navigationManager.NavigateTo(backPageUrl);
    }

    public void Login(string loginPath = "authentication/login", MsalLoginOptions? loginOptions = null)
    {
        ValidateLocalTarget(loginPath, nameof(loginPath));

        if (loginOptions?.ReturnUrl is not null)
            ValidateLocalTarget(loginOptions.ReturnUrl, nameof(loginOptions.ReturnUrl));

        var opts = new InteractiveRequestOptions
        {
            Interaction = InteractionType.SignIn,
            ReturnUrl = (loginOptions?.ReturnUrl)!,
            Scopes = (loginOptions?.Scopes)!
        };

        string? prompt = null;

        if (loginOptions?.Prompt != null && loginOptions.Prompt != SignInPrompt.Default)
        {
            prompt = loginOptions.Prompt.Value;
        }

        if (prompt.HasContent())
        {
            // Add prompt first so ExtraParameters can't override it accidentally.
            opts.TryAddAdditionalParameter("prompt", prompt);
        }

        // Add any extra params (domain_hint, login_hint, etc.)
        if (loginOptions?.ExtraParameters is not null)
        {
            foreach (KeyValuePair<string, string> kv in loginOptions.ExtraParameters)
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(kv.Key);
                ArgumentNullException.ThrowIfNull(kv.Value);

                // Respect previously-added keys; TryAdd will no-op on duplicates.
                opts.TryAddAdditionalParameter(kv.Key, kv.Value);
            }
        }

        _navigationManager.NavigateToLogin(loginPath, opts);
    }

    public void LoginSelectAccount(string loginPath = "authentication/login", string? returnUrl = null, IEnumerable<string>? scopes = null)
    {
        var options = new MsalLoginOptions
        {
            ReturnUrl = returnUrl,
            Scopes = scopes,
            Prompt = SignInPrompt.SelectAccount
        };

        Login(loginPath, options);
    }

    public void Logout(string logoutPath = "authentication/logout", string? returnUrl = null)
    {
        ValidateLocalTarget(logoutPath, nameof(logoutPath));

        if (returnUrl is not null)
            ValidateLocalTarget(returnUrl, nameof(returnUrl));

        _navigationManager.NavigateToLogout(logoutPath, returnUrl);
    }

    private void OnLocationChanged(object? sender, LocationChangedEventArgs e)
    {
        EnsureSize();
        _history.Add(e.Location);
    }

    public void Reload(bool forceLoad)
    {
        _navigationManager.NavigateTo(_navigationManager.Uri, forceLoad);
    }

    private void EnsureSize()
    {
        if (_history.Count < _minHistorySize + _additionalHistorySize)
            return;

        _history.RemoveRange(0, _history.Count - _minHistorySize);
    }

    public Uri GetCurrentUri()
    {
        string current = _navigationManager.Uri;
        Uri? cached = _currentUri;
        if (cached is not null && cached.OriginalString == current)
            return cached;

        return _currentUri = _navigationManager.ToAbsoluteUri(current);
    }

    private void ValidateLocalTarget(string target, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(target, parameterName);

        Uri absoluteTarget = _navigationManager.ToAbsoluteUri(target);
        string baseUri = _navigationManager.BaseUri;
        Uri? applicationBase = _applicationBase;
        if (applicationBase is null || applicationBase.OriginalString != baseUri)
            _applicationBase = applicationBase = new Uri(baseUri, UriKind.Absolute);


        if (!applicationBase.IsBaseOf(absoluteTarget))
            throw new ArgumentException("Authentication navigation targets must remain within the application base URI.", parameterName);
    }

    /// <summary>
    /// Asynchronously releases resources used by the current instance.
    /// </summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public ValueTask DisposeAsync()
    {
        _navigationManager.LocationChanged -= OnLocationChanged;

        return ValueTask.CompletedTask;
    }
}
