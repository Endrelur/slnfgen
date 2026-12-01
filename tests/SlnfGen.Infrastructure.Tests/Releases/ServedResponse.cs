using System.Text;

namespace SlnfGen.Infrastructure.Tests.Releases;

/// <summary>
/// One response that the test server sends for a path.
/// </summary>
/// <param name="StatusCode">The HTTP status code.</param>
/// <param name="Body">The body bytes.</param>
/// <param name="Headers">Extra headers, such as Location for a redirect.</param>
/// <param name="SendContentLength">True when the response declares its length; false for a body that ends with the connection.</param>
/// <param name="StallAfterFirstByte">When set, the server sends one byte of the body and waits this long before it ends.</param>
/// <param name="ByteInterval">When set, the server sends the body one byte at a time with this pause after each byte.</param>
internal sealed record ServedResponse(
    int StatusCode,
    byte[] Body,
    IReadOnlyDictionary<string, string> Headers,
    bool SendContentLength = true,
    TimeSpan? StallAfterFirstByte = null,
    TimeSpan? ByteInterval = null)
{
    /// <summary>
    /// Creates a response with a text body.
    /// </summary>
    /// <param name="statusCode">The HTTP status code.</param>
    /// <param name="text">The body, as UTF-8 text.</param>
    /// <returns>The response.</returns>
    public static ServedResponse Status(int statusCode, string text)
    {
        return new ServedResponse(statusCode, Encoding.UTF8.GetBytes(text), new Dictionary<string, string>(StringComparer.Ordinal));
    }

    /// <summary>
    /// Creates a successful response with a body of bytes.
    /// </summary>
    /// <param name="body">The body bytes.</param>
    /// <returns>The response.</returns>
    public static ServedResponse Ok(byte[] body)
    {
        return new ServedResponse(200, body, new Dictionary<string, string>(StringComparer.Ordinal));
    }

    /// <summary>
    /// Creates a redirect to another address.
    /// </summary>
    /// <param name="location">The address to redirect to.</param>
    /// <returns>The response.</returns>
    public static ServedResponse RedirectTo(string location)
    {
        return new ServedResponse(302, [], new Dictionary<string, string>(StringComparer.Ordinal) { ["Location"] = location });
    }
}
