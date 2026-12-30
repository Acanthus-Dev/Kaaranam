namespace Kaaranam.Evidence;

/// <summary>The facts collected for one request. Safe to use from parallel work in the request.</summary>
internal sealed class RequestEvidence
{
    private readonly Lock _lock = new();
    private readonly List<AuthenticationFact> _authentication = [];

    /// <summary>Grows with every fact, so that a cached explanation can be recognised as old.</summary>
    public int Version { get; private set; }

    public Exception? Exception { get; private set; }

    public bool ExceptionEscaped { get; private set; }

    public BindingFact? Binding { get; private set; }

    public Exception? BodyReadFailure { get; private set; }

    public AuthorizationFact? Authorization { get; private set; }

    public bool AuthenticationChallenged { get; private set; }

    public string? DefaultScheme { get; private set; }

    public CorsFact? Cors { get; private set; }

    public bool NoCorsPolicy { get; private set; }

    public MvcFact? Mvc { get; private set; }

    public IReadOnlyList<ModelErrorFact>? ValidationErrors { get; private set; }

    public bool InvalidMvcJson { get; private set; }

    public bool NoFormatter { get; private set; }

    public bool RateLimited { get; private set; }

    /// <summary>The framework's request timeout ended the request.</summary>
    public bool TimedOut { get; private set; }

    /// <summary>The exception handler took a cancelled request for a caller who has left.</summary>
    public bool HandledAsAborted { get; private set; }

    public bool HostRejected { get; private set; }

    public string? RejectedHost { get; private set; }

    public IReadOnlyList<AuthenticationFact> Authentication
    {
        get
        {
            lock (_lock)
            {
                return [.. _authentication];
            }
        }
    }

    // For most facts the first one is the cause; what follows is a consequence.

    public void AddException(Exception exception, bool escaped = false)
    {
        lock (_lock)
        {
            Exception ??= exception;
            ExceptionEscaped |= escaped;
            Version++;
        }
    }

    public void AddBinding(BindingFact fact)
    {
        lock (_lock)
        {
            Binding ??= fact;
            Version++;
        }
    }

    public void AddBodyReadFailure(Exception exception)
    {
        lock (_lock)
        {
            BodyReadFailure ??= exception;
            Version++;
        }
    }

    public void AddAuthentication(AuthenticationFact fact)
    {
        lock (_lock)
        {
            // A scheme can be asked more than once. Only its last answer counts.
            _authentication.RemoveAll(f => f.Scheme == fact.Scheme);
            _authentication.Add(fact);
            Version++;
        }
    }

    public void AddAuthorization(AuthorizationFact fact)
    {
        lock (_lock)
        {
            Authorization ??= fact;
            Version++;
        }
    }

    public void AddChallenge(string? defaultScheme)
    {
        lock (_lock)
        {
            AuthenticationChallenged = true;
            DefaultScheme ??= defaultScheme;
            Version++;
        }
    }

    public void AddCors(CorsFact fact)
    {
        lock (_lock)
        {
            Cors ??= fact;
            Version++;
        }
    }

    public void AddMvc(MvcFact fact)
    {
        lock (_lock)
        {
            Mvc ??= fact;
            Version++;
        }
    }

    public void AddValidationErrors(IReadOnlyList<ModelErrorFact> errors)
    {
        lock (_lock)
        {
            ValidationErrors ??= errors;
            Version++;
        }
    }

    public void SetNoCorsPolicy() => Set(() => NoCorsPolicy = true);

    public void SetInvalidMvcJson() => Set(() => InvalidMvcJson = true);

    public void SetNoFormatter() => Set(() => NoFormatter = true);

    public void SetRateLimited() => Set(() => RateLimited = true);

    public void SetTimedOut() => Set(() => TimedOut = true);

    public void SetHandledAsAborted() => Set(() => HandledAsAborted = true);

    public void SetHostRejected(string? host) => Set(() =>
    {
        HostRejected = true;
        RejectedHost = host;
    });

    private void Set(Action change)
    {
        lock (_lock)
        {
            change();
            Version++;
        }
    }
}
