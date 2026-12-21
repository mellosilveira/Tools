# MelloSilveiraTools.Legal.Integrations

Native AOT-compatible (`IsAotCompatible=true`) skeleton package for external legal integrations (DataJud, DJEN, and tenant BYOK / fallback AI providers) used by `MelloSilveiraTools.Legal`.

## Registration

```csharp
services.AddLegalIntegrationsServices(new LegalIntegrationsSettings
{
    UseMockIntegrations = false,
    FallbackAiApiKey = null,
    FallbackDatajudApiKey = null
});
```
