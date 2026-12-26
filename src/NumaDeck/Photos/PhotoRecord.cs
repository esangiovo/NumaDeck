using System;

namespace NumaDeck
{
    /// <summary>
    /// Origin and license of a stored card photo.
    /// </summary>
    internal class PhotoRecord
    {
        public string Source = "", Title, Author, License, Page;
        public bool IsSimilarModel;
        public int ChoiceIndex;
        public DateTime When;
    } // Source: commons, own, drawing or empty.
}
