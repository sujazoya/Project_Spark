using UnityEngine;
namespace ProjectSpark.GlobalServices.Commerce
{
    [CreateAssetMenu(menuName="Project Spark/Commerce/Preview Catalog")]
    public sealed class SparkCommerceCatalog : ScriptableObject
    {
        public CommerceProduct[] products = SparkCommercePolicy.Defaults();
    }
}
