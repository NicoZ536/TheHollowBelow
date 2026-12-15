namespace HollowBelow.Story
{
    /// <summary>Asks the story overlay to open the reading view for a document ("doc.*").</summary>
    public readonly struct DocumentOpenRequested
    {
        public DocumentOpenRequested(string documentId)
        {
            DocumentId = documentId ?? string.Empty;
        }

        public string DocumentId { get; }
    }
}
