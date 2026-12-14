namespace Morphogenesis.Core.Genetics;

/// <summary>
/// A genome is an ordered sequence of genes. Cells do not own a copy of the
/// genome: they only hold a program counter (the index of the next gene to
/// read) and an energy (the number of divisions they may still perform).
/// </summary>
public sealed class Genome
{
    public const string Format = "morphogenesis.genome";

    public const int Version = 1;

    public string Name { get; set; } = "unnamed";

    /// <summary>
    /// Distance between a parent cell and its child after a division.
    /// </summary>
    public double CellSpacing { get; set; } = 1.0;

    public List<Gene> Genes { get; set; } = new List<Gene>();

    public int Count => Genes.Count;

    public Gene this[int index] => Genes[Wrap(index)];

    /// <summary>
    /// Program counters wrap around the genome, so any index is readable.
    /// </summary>
    public int Wrap(int index)
    {
        int count = Genes.Count;
        return ((index % count) + count) % count;
    }

    public void Validate()
    {
        if (Genes == null || Genes.Count == 0)
        {
            throw new InvalidGenomeException("A genome must contain at least one gene.");
        }
        if (CellSpacing <= 0.0)
        {
            throw new InvalidGenomeException("CellSpacing must be strictly positive.");
        }
        for (int i = 0; i < Genes.Count; i++)
        {
            Gene gene = Genes[i];
            if (gene == null)
            {
                throw new InvalidGenomeException($"Gene {i} is null.");
            }
            if (gene.Divisions < 0)
            {
                throw new InvalidGenomeException($"Gene {i} has a negative division count.");
            }
            if (gene.StartIndex < 0)
            {
                throw new InvalidGenomeException($"Gene {i} has a negative start index.");
            }
            if (double.IsNaN(gene.Direction.X) || double.IsNaN(gene.Direction.Y) || double.IsNaN(gene.Direction.Z))
            {
                throw new InvalidGenomeException($"Gene {i} has a NaN direction.");
            }
        }
    }

    public Genome Clone()
    {
        Genome copy = new Genome
        {
            Name = Name,
            CellSpacing = CellSpacing,
            Genes = new List<Gene>(Genes.Count)
        };
        foreach (Gene gene in Genes)
        {
            copy.Genes.Add(gene.Clone());
        }
        return copy;
    }
}

/// <summary>
/// Thrown when a genome fails validation on construction or import.
/// </summary>
public sealed class InvalidGenomeException : Exception
{
    public InvalidGenomeException(string message) : base(message)
    {
    }
}
