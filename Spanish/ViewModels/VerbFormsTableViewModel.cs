using System;
using System.Collections.Generic;
using System.Linq;
using Spanish.Core;

namespace Spanish.ViewModels;

/// <summary>One person's forms in <see cref="VerbFormsTableViewModel"/>.</summary>
public record VerbFormRow(string Person, string Present, string Preterite, string Imperfect);

/// <summary>One tense's forms on a line, in person order, for a screen too narrow for a column per tense.</summary>
/// <param name="Forms">The forms joined by a no-break space and " · ", so a line breaks only after a dot, never inside a form.</param>
public record VerbTenseLine(string Tense, string Forms);

/// <summary>A verb's forms laid out like the verb editor; shown after a wrong conjugation.</summary>
public class VerbFormsTableViewModel
{
    /// <summary>Shown for a form the verb doesn't have (e.g. a tense that was left empty).</summary>
    public const string Missing = "—";

    /// <summary>Between the forms of a tense line; the no-break space keeps each dot with the form before it.</summary>
    public const string Separator = "\u00A0· ";

    public VerbFormsTableViewModel(Verb verb)
    {
        ArgumentNullException.ThrowIfNull(verb);
        Rows = Enumerable.Range(0, Verb.PersonCount)
            .Select(i => new VerbFormRow(Verb.PersonLabels[i], At(verb.PresentConjugations, i),
                At(verb.PreteriteConjugations, i), At(verb.ImperfectConjugations, i)))
            .ToList();
        Lines =
        [
            new("Present", string.Join(Separator, Rows.Select(r => r.Present))),
            new("Preterite", string.Join(Separator, Rows.Select(r => r.Preterite))),
            new("Imperfect", string.Join(Separator, Rows.Select(r => r.Imperfect)))
        ];
        Gerund = OrMissing(verb.NonPersonalGerund);
    }

    public IReadOnlyList<VerbFormRow> Rows { get; }

    /// <summary>The same forms as <see cref="Rows"/>, a tense to a line.</summary>
    public IReadOnlyList<VerbTenseLine> Lines { get; }

    public string Gerund { get; }

    // A hand-edited file may hold fewer forms than persons.
    private static string At(string[] forms, int index) => index < forms.Length ? OrMissing(forms[index]) : Missing;

    private static string OrMissing(string? form) => string.IsNullOrWhiteSpace(form) ? Missing : form.Trim();
}
