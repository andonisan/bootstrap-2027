namespace Bootstrap.BuildingBlocks.Results;

/// <summary>
/// What an operation that can fail in an expected way returns: its value, or the <see cref="Error"/> that says why not.
/// A C# 15 union, so a switch over it names both cases, plus <c>null</c> for <c>default(Result&lt;T&gt;)</c>, which holds
/// neither (CQS010 forbids a discard arm). It never crosses the wire: an endpoint translates it with
/// <see cref="Http.ResultHttp.ToHttp{T, TOk}(Result{T}, Func{T, TOk})"/> (CQS011).
/// </summary>
public union Result<T>(T, Error);
