
namespace NumaDeck
{
    /// <summary>
    /// A candidate photo returned by the Wikimedia Commons search.
    /// </summary>
    internal class FoundPhoto
    {
        public string Title, Url, Author, License, Page;
        public double Score;
        public bool IsSimilarModel;
    }
}
