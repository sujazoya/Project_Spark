// Optional integration source. Do not define SPARK_COMMERCE_IAP5 until an approved IAP v5
// package is installed and this adapter is reviewed against that exact version.
#if SPARK_COMMERCE_IAP5
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Purchasing;
namespace ProjectSpark.GlobalServices.Commerce
{
    public sealed class SparkCommerceIapProbe : MonoBehaviour
    {
        [SerializeField] SparkCommerceCatalog catalog;
        [SerializeField] bool allowTestCatalogRead;
        StoreController controller;
        bool started;
        public string Status { get; private set; } = "DISABLED";
        public int ProductsFetched { get; private set; }
        // Explicit operator action only; not called by the preview or gameplay.
        [ContextMenu("Read test store catalog")]
        public async void ReadCatalog()
        {
            if (started || !isActiveAndEnabled || !allowTestCatalogRead || Application.isEditor || !Debug.isDebugBuild || Application.platform!=RuntimePlatform.Android || Application.identifier!="com.sarabix.spark" || catalog==null || !SparkCommercePolicy.ValidCatalog(catalog.products)){Status="BLOCKED";return;}
            var definitions=new List<ProductDefinition>();
            foreach(var p in catalog.products)if(p.approved)definitions.Add(new ProductDefinition(p.id,p.kind==CommerceKind.Subscription?ProductType.Subscription:ProductType.NonConsumable));
            if(definitions.Count==0){Status="NO_APPROVED_PRODUCTS";return;}
            started=true;Status="CONNECTING";
            try{
                controller=UnityIAPServices.StoreController();
                controller.OnProductsFetched+=OnProducts;
                controller.OnProductsFetchFailed+=OnFailure;
                controller.OnPurchasePending+=OnPending;
                await controller.Connect();
                if(this==null||!isActiveAndEnabled)return;
                Status="FETCHING";controller.FetchProducts(definitions);
            }catch{Status="CONNECTION_FAILED";}
        }
        void OnProducts(List<Product> products){ProductsFetched=products==null?0:products.Count;Status="CATALOG_ONLY";}
        void OnFailure(ProductFetchFailed failure){Status="FETCH_FAILED";}
        void OnPending(PendingOrder order){Status="PENDING_NOT_PROCESSED";}
        void OnDestroy(){if(controller==null)return;controller.OnProductsFetched-=OnProducts;controller.OnProductsFetchFailed-=OnFailure;controller.OnPurchasePending-=OnPending;}
    }
}
#endif
