namespace DashSpec.Execution.Runtime;

/// <summary>A family payload that has a fuller version for the expanded view (detail view): the card shows one, the expanded view shows the other.</summary>
public interface IDetailViewPayload
{
    bool HasDetail { get; }

    object ForView(bool detailView);
}
