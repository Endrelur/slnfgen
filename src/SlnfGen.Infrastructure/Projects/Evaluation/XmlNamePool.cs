using System.Collections.Concurrent;
using System.Xml;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Lends name tables to the XML readers of a run, so that element and attribute names are stored once per run instead of once
/// per file. A name table is not safe to share between threads, so each parse borrows one and gives it back.
/// </summary>
internal sealed class XmlNamePool
{
    private readonly ConcurrentBag<XmlNameTable> tables = [];

    /// <summary>
    /// Borrows a name table.
    /// </summary>
    /// <returns>A table that no other parse uses until it is given back.</returns>
    public XmlNameTable Rent()
    {
        return tables.TryTake(out XmlNameTable? table) ? table : new NameTable();
    }

    /// <summary>
    /// Gives a borrowed name table back.
    /// </summary>
    /// <param name="table">The table.</param>
    public void Return(XmlNameTable table)
    {
        tables.Add(table);
    }
}
