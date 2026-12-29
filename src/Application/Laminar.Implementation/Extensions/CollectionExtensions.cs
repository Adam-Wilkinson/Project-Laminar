namespace Laminar.Implementation.Extensions;

public static class CollectionExtensions
{
    extension<T>(ICollection<T> collection)
    {
        public bool AddWithoutDuplicating(T newItem)
        {
            if (collection.Contains(newItem))
            {
                return false;
            }
            
            collection.Add(newItem);
            return true;
        }
    }
}