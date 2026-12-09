namespace ChatApi.Contracts;

public sealed class InterestSelectionRequest
{
    public List<int> InterestIds { get; set; } = new();
}