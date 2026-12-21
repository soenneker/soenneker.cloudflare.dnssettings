using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Kiota.Abstractions;
using Soenneker.Cloudflare.DnsSettings.Abstract;
using Soenneker.Cloudflare.OpenApiClient.Models;
using Soenneker.Cloudflare.OpenApiClient.Zones.Item.Dnssec;
using Soenneker.Cloudflare.Utils.Client.Abstract;
using Soenneker.Extensions.Task;
using Soenneker.Extensions.ValueTask;

namespace Soenneker.Cloudflare.DnsSettings;

/// <inheritdoc cref="ICloudflareDnsSettingsUtil" />
public sealed class CloudflareDnsSettingsUtil : ICloudflareDnsSettingsUtil
{
    private static readonly Action<ILogger, string?, Exception?> _logGetDnssecStatus =
        LoggerMessage.Define<string?>(LogLevel.Information, default, "Getting DNSSEC status for zone {ZoneId}");

    private static readonly Action<ILogger, string?, string?, Exception?> _logGetDnssecStatusResult =
        LoggerMessage.Define<string?, string?>(LogLevel.Information, default, "DNSSEC status for zone {ZoneId}: {Status}");

    private static readonly Action<ILogger, string?, string?, Exception?> _logGetDnssecStatusFailed =
        LoggerMessage.Define<string?, string?>(LogLevel.Error, default, "Failed to get DNSSEC status for zone {ZoneId}. Error: {ErrorMessage}");

    private static readonly Action<ILogger, string?, Exception?> _logGetDnssecDetails =
        LoggerMessage.Define<string?>(LogLevel.Information, default, "Getting DNSSEC details for zone {ZoneId}");

    private static readonly Action<ILogger, string?, DnssecStatus?, bool?, bool?, bool?, Exception?> _logGetDnssecDetailsSucceeded =
        LoggerMessage.Define<string?, DnssecStatus?, bool?, bool?, bool?>(LogLevel.Information, default, "Retrieved DNSSEC details for zone {ZoneId}. Status: {Status}, MultiSigner: {MultiSigner}, Presigned: {Presigned}, NSEC3: {Nsec3}");

    private static readonly Action<ILogger, string?, Exception?> _logGetDnssecDetailsWarning =
        LoggerMessage.Define<string?>(LogLevel.Warning, default, "No DNSSEC details found for zone {ZoneId}");

    private static readonly Action<ILogger, string?, string?, Exception?> _logGetDnssecDetailsFailed =
        LoggerMessage.Define<string?, string?>(LogLevel.Error, default, "Failed to get DNSSEC details for zone {ZoneId}. Error: {ErrorMessage}");

    private static readonly Action<ILogger, string?, Exception?> _logEnableDnssec =
        LoggerMessage.Define<string?>(LogLevel.Information, default, "Enabling DNSSEC for zone {ZoneId}");

    private static readonly Action<ILogger, string?, Exception?> _logEnableDnssecSucceeded =
        LoggerMessage.Define<string?>(LogLevel.Information, default, "Successfully enabled DNSSEC for zone {ZoneId}");

    private static readonly Action<ILogger, string?, bool, Exception?> _logEnableDnssecWarning =
        LoggerMessage.Define<string?, bool>(LogLevel.Warning, default, "Failed to enable DNSSEC for zone {ZoneId}. Response success: {Success}");

    private static readonly Action<ILogger, string?, string?, Exception?> _logEnableDnssecFailed =
        LoggerMessage.Define<string?, string?>(LogLevel.Error, default, "Failed to enable DNSSEC for zone {ZoneId}. Error: {ErrorMessage}");

    private static readonly Action<ILogger, string?, Exception?> _logDisableDnssec =
        LoggerMessage.Define<string?>(LogLevel.Information, default, "Disabling DNSSEC for zone {ZoneId}");

    private static readonly Action<ILogger, string?, Exception?> _logDisableDnssecSucceeded =
        LoggerMessage.Define<string?>(LogLevel.Information, default, "Successfully disabled DNSSEC for zone {ZoneId}");

    private static readonly Action<ILogger, string?, bool, Exception?> _logDisableDnssecWarning =
        LoggerMessage.Define<string?, bool>(LogLevel.Warning, default, "Failed to disable DNSSEC for zone {ZoneId}. Response success: {Success}");

    private static readonly Action<ILogger, string?, string?, Exception?> _logDisableDnssecFailed =
        LoggerMessage.Define<string?, string?>(LogLevel.Error, default, "Failed to disable DNSSEC for zone {ZoneId}. Error: {ErrorMessage}");

    private readonly ICloudflareClientUtil _clientUtil;
    private readonly ILogger<CloudflareDnsSettingsUtil> _logger;

    public CloudflareDnsSettingsUtil(ICloudflareClientUtil clientUtil, ILogger<CloudflareDnsSettingsUtil> logger)
    {
        _clientUtil = clientUtil;
        _logger = logger;
    }

    public async ValueTask<bool> GetDnssecStatus(string zoneId, CancellationToken cancellationToken = default)
    {
        _logGetDnssecStatus(_logger, zoneId, null);
        try
        {
            IRequestAdapter adapter = await _clientUtil.GetRequestAdapter(cancellationToken).NoSync();
            DnssecDnssecResponseSingle? response = await BuildDnssec(adapter, zoneId).GetAsync(cancellationToken: cancellationToken).NoSync();
            bool isActive = response?.Result?.Status == DnssecStatus.Active;
            _logGetDnssecStatusResult(_logger, zoneId, isActive ? "Active" : "Inactive", null);
            return isActive;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            if (_logger.IsEnabled(LogLevel.Error))
                _logGetDnssecStatusFailed(_logger, zoneId, ex.Message, ex);
            return false;
        }
    }

    public async ValueTask<DnssecDnssec?> GetDnssecDetails(string zoneId, CancellationToken cancellationToken = default)
    {
        _logGetDnssecDetails(_logger, zoneId, null);
        try
        {
            IRequestAdapter adapter = await _clientUtil.GetRequestAdapter(cancellationToken).NoSync();
            DnssecDnssecResponseSingle? response = await BuildDnssec(adapter, zoneId).GetAsync(cancellationToken: cancellationToken).NoSync();
            
            if (response?.Result != null)
            {
                _logGetDnssecDetailsSucceeded(_logger, zoneId, response.Result.Status, response.Result.DnssecMultiSigner, response.Result.DnssecPresigned, response.Result.DnssecUseNsec3, null);
            }
            else
            {
                _logGetDnssecDetailsWarning(_logger, zoneId, null);
            }
            
            return response?.Result;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            if (_logger.IsEnabled(LogLevel.Error))
                _logGetDnssecDetailsFailed(_logger, zoneId, ex.Message, ex);
            return null;
        }
    }

    public async ValueTask<bool> EnableDnssec(string zoneId, CancellationToken cancellationToken = default)
    {
        _logEnableDnssec(_logger, zoneId, null);
        try
        {
            IRequestAdapter adapter = await _clientUtil.GetRequestAdapter(cancellationToken).NoSync();
            var requestBody = new DnssecEditDnssecStatusRequest
            {
                Status = DnssecEditDnssecStatusRequestStatus.Active
            };
            DnssecDnssecResponseSingle? response = await BuildDnssec(adapter, zoneId).PatchAsync(requestBody, cancellationToken: cancellationToken).NoSync();
            bool success = response?.Success ?? false;
            
            if (success)
            {
                _logEnableDnssecSucceeded(_logger, zoneId, null);
            }
            else
            {
                _logEnableDnssecWarning(_logger, zoneId, success, null);
            }
            
            return success;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            if (_logger.IsEnabled(LogLevel.Error))
                _logEnableDnssecFailed(_logger, zoneId, ex.Message, ex);
            return false;
        }
    }

    public async ValueTask<bool> DisableDnssec(string zoneId, CancellationToken cancellationToken = default)
    {
        _logDisableDnssec(_logger, zoneId, null);
        try
        {
            IRequestAdapter adapter = await _clientUtil.GetRequestAdapter(cancellationToken).NoSync();
            var requestBody = new DnssecEditDnssecStatusRequest
            {
                Status = DnssecEditDnssecStatusRequestStatus.Disabled
            };
            DnssecDnssecResponseSingle? response = await BuildDnssec(adapter, zoneId).PatchAsync(requestBody, cancellationToken: cancellationToken).NoSync();
            bool success = response?.Success ?? false;
            
            if (success)
            {
                _logDisableDnssecSucceeded(_logger, zoneId, null);
            }
            else
            {
                _logDisableDnssecWarning(_logger, zoneId, success, null);
            }
            
            return success;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            if (_logger.IsEnabled(LogLevel.Error))
                _logDisableDnssecFailed(_logger, zoneId, ex.Message, ex);
            return false;
        }
    }

    internal static DnssecRequestBuilder BuildDnssec(IRequestAdapter adapter, string zoneId)
    {
        string baseUrl = adapter.BaseUrl ?? throw new InvalidOperationException("The Cloudflare request adapter has no base URL.");
        return new DnssecRequestBuilder(new Dictionary<string, object> { ["baseurl"] = baseUrl, ["zoneId"] = zoneId }, adapter);
    }
}
