# EdwinLandy.Utilities

Modern **C# 14 / .NET 10 LTS** utility class libraries refactored from the original VB.NET `akachuck.utilities` project.

## Projects

- **`EdwinLandy.Utilities.Serialization`** (`Serialization/`) — `System.Text.Json`-backed serialization helpers (`Json<T>`) for streams, files, byte spans, UTF-8 strings, and Base64 strings.
- **`EdwinLandy.Utilities.Encryption`** (`Encryption/`) — Symmetric encryption and key-rotation helpers built on modern `System.Security.Cryptography` (`AesGcm`, `Aes`, PBKDF2-SHA256 via `Rfc2898DeriveBytes.Pbkdf2`, and `RandomNumberGenerator`).
- **`EdwinLandy.Utilities.CredentialManagement`** (`CredentialManagement/`) — Versioned credential abstractions (`Credential`, `ICredentialCache<T>`, `ICredentialStore<T>`, `FileSystemCredentialCache<T>`, `UsernamePasswordCredential`, and `CredentialManager<TCredential>`).
- **`EdwinLandy.Utilities.AWS`** (`AWSHelpers/`) — Async helpers built on AWS SDK for .NET v4 (`AWSSDK.S3`, `AWSSDK.IdentityManagement`, `AWSSDK.SecretsManager`, `AWSSDK.Core`) for S3 transactions, client-side encrypted S3 object storage, `S3CredentialStore<T>`, `SecretsManagerCredentialStore<T>`, IAM credentials, and EC2 Instance Profile credentials.
- **`EdwinLandy.Utilities.RestClient`** (`RestClient/`) — Extensible REST API wrappers (`RestHttpClientBase` inheriting from `HttpClient`, `RestRequestBase<TData>`, `RestResultBase<TData>`, `JsonRestRequest<TData>`, and `JsonRestResult<TData>`) backed by `EdwinLandy.Utilities.Serialization.Json<T>`.

## Build & Test

```bash
dotnet build Utilities.slnx
dotnet test Utilities.slnx
```

## License

Licensed under the [GNU General Public License v3.0](LICENSE.txt).
