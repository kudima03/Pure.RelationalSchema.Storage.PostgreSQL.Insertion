using System.Collections;
using System.Diagnostics;
using Pure.HashCodes;
using Pure.Primitives.Abstractions.Char;
using Pure.Primitives.Abstractions.String;
using Char = Pure.Primitives.Char.Char;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Insertion.Tests.Fakes;

/// <summary>
/// The wrapped string, which reports every read of its text made while hashing it, which is a read
/// with a method of <c>Pure.HashCodes</c> on the call stack. Other reads, such as
/// comparing the text, are not reported.
/// </summary>
internal sealed record StringWithCountedHashes : IString
{
    private readonly IString _origin;

    private readonly Action _hashed;

    public StringWithCountedHashes(IString origin, Action hashed)
    {
        _origin = origin;
        _hashed = hashed;
    }

    public string TextValue
    {
        get
        {
            if (
                new StackTrace()
                    .GetFrames()
                    .Any(x =>
                        x.GetMethod()?.DeclaringType?.Assembly
                        == typeof(DeterminedHash).Assembly
                    )
            )
            {
                _hashed();
            }
            return _origin.TextValue;
        }
    }

    public IEnumerator<IChar> GetEnumerator()
    {
        return TextValue.Select(x => new Char(x)).GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}
