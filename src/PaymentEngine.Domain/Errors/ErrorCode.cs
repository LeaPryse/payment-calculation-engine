namespace PaymentEngine.Domain;

public enum ErrorCode
{
    InvalidJson,
    MissingField,
    InvalidDate,
    InvalidPeriod,
    MissingDataKey,

    InvalidComponent,
    DuplicateComponent,
    UnknownDependency,
    DependencyInLaterLayer,
    DependencyCycle,
    InvalidLayer,
    OverlappingValidity,
    InvalidReferenceData,

    MissingPrice,
    MissingRule,
    DependencyFailed,
    UndeclaredDependency,
    UpstreamIncomplete,
    ComponentException
}
