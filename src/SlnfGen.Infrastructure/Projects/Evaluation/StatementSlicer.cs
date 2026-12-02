namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Cuts the statements of a file down to its slice: the definitions of relevant properties, the ProjectReference items, the
/// imports that can change a reference, and the groups and Choose elements that hold any of these. Everything else cannot
/// change a reference, so it is never evaluated and never reported.
/// </summary>
/// <param name="names">The relevant property names.</param>
/// <param name="outline">The outline of the file, which tells what each import leads to.</param>
/// <param name="run">The run, which knows the trees of the imported files.</param>
internal sealed class StatementSlicer(RelevantNames names, FileOutline outline, EvaluationRun run)
{
    /// <summary>
    /// Cuts a list of statements down to the slice.
    /// </summary>
    /// <param name="statements">The statements, in document order.</param>
    /// <returns>The statements of the slice, in document order; the same list when nothing is cut.</returns>
    public IReadOnlyList<Statement> Slice(IReadOnlyList<Statement> statements)
    {
        List<Statement>? kept = null;
        for (int index = 0; index < statements.Count; index++)
        {
            Statement statement = statements[index];
            Statement? sliced = SliceOne(statement);
            if (kept is null && !ReferenceEquals(sliced, statement))
            {
                kept = new List<Statement>(statements.Count);
                for (int earlier = 0; earlier < index; earlier++)
                {
                    kept.Add(statements[earlier]);
                }
            }

            if (kept is not null && sliced is not null)
            {
                kept.Add(sliced);
            }
        }

        return kept is null ? statements : kept;
    }

    private Statement? SliceOne(Statement statement)
    {
        return statement switch
        {
            PropertyStatement property => names.Contains(property.Name) ? property : null,
            ItemStatement => statement,
            ImportStatement import => ImportRelevance.IsRelevant(import, outline, run, names) ? import : null,
            BlockStatement block => SliceBlock(block),
            ChooseStatement choose => SliceChoose(choose),
            _ => statement,
        };
    }

    private BlockStatement? SliceBlock(BlockStatement block)
    {
        IReadOnlyList<Statement> body = Slice(block.Body);
        if (body.Count == 0)
        {
            return null;
        }

        return ReferenceEquals(body, block.Body) ? block : block with
        {
            Body = body
        };
    }

    private ChooseStatement? SliceChoose(ChooseStatement choose)
    {
        bool changed = false;
        bool any = false;
        List<Branch> whens = new(choose.Whens.Count);
        foreach (Branch when in choose.Whens)
        {
            IReadOnlyList<Statement> body = Slice(when.Body);
            changed |= !ReferenceEquals(body, when.Body);
            any |= body.Count > 0;
            whens.Add(ReferenceEquals(body, when.Body) ? when : when with
            {
                Body = body
            });
        }

        IReadOnlyList<Statement>? otherwise = choose.Otherwise is null ? null : Slice(choose.Otherwise);
        changed |= !ReferenceEquals(otherwise, choose.Otherwise);
        any |= otherwise is { Count: > 0 };
        if (!any)
        {
            return null;
        }

        return changed ? choose with
        {
            Whens = whens,
            Otherwise = otherwise
        } : choose;
    }
}
