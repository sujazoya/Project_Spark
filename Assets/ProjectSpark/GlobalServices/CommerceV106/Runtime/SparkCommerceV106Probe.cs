using System;
using UnityEngine;
using ProjectSpark.GlobalServices.Identity;
using ProjectSpark.GlobalServices.Commerce;
#if SPARK_V106_IAP_READONLY && UNITY_ANDROID && DEVELOPMENT_BUILD && !UNITY_EDITOR && !SPARK_COMMERCE_IAP5
using System.Collections.Generic;
using UnityEngine.Purchasing;
#endif
namespace ProjectSpark.GlobalServices.CommerceV106 {
    [DisallowMultipleComponent] public sealed class SparkCommerceV106Probe:MonoBehaviour {
        [SerializeField] bool explicitReadApproval, isolatedTestStore;
        [SerializeField] string approvedStagingProject;
        [SerializeField] string productionProject;
        [SerializeField] string[] approvedProductIds = new string[0];
        public string Status{get;private set;}="LOCKED";
        public string[] CatalogDisplay{get;private set;}=new string[0];
        public int ProductCount{get;private set;} public int PendingNotifications{get;private set;}
        public int RestoredConfirmed{get;private set;} public int RestoredPending{get;private set;} public int RestoredDeferred{get;private set;}
        public static bool AdapterCompiled {
            get {
#if SPARK_V106_IAP_READONLY && UNITY_ANDROID && DEVELOPMENT_BUILD && !UNITY_EDITOR && !SPARK_COMMERCE_IAP5
                return true;
#else
                return false;
#endif
            }
        }
#if SPARK_V106_IAP_READONLY && UNITY_ANDROID && DEVELOPMENT_BUILD && !UNITY_EDITOR && !SPARK_COMMERCE_IAP5
        static bool attempted; StoreController controller; SparkIdentityManager manager; string uid; bool invalid, connected, fetching;
        bool Current()=>!invalid && manager && SparkIdentityManager.Instance==manager && manager.CloudReady && !manager.Busy && !manager.IsAnonymous && manager.CloudUid==uid && isActiveAndEnabled;
        void Changed(){if(!Current()){invalid=true;CatalogDisplay=new string[0];ProductCount=0;RestoredConfirmed=RestoredPending=RestoredDeferred=PendingNotifications=0;Status="SESSION_INVALIDATED";}}
        [ContextMenu("Read approved staging catalog (no purchase)")]
        public async void ReadCatalog(){
            manager=SparkIdentityManager.Instance;
            var settings=Resources.Load<SparkIdentitySettings>("SparkIdentitySettings"); var core=Resources.Load<SparkGlobalServicesSettings>("SparkGlobalServicesSettings");
            if(attempted || !isActiveAndEnabled || !settings || !core || core.environment!=SparkEnvironment.Staging || !ProjectSpark.GlobalServices.GuardianV105.GuardianV105Policy.DistinctProjects(approvedStagingProject,productionProject) || settings.expectedFirebaseProject!=approvedStagingProject || !CommerceV106Policy.ReadGate(Application.platform==RuntimePlatform.Android && Debug.isDebugBuild && !Application.isEditor,explicitReadApproval,isolatedTestStore,manager && manager.CloudReady && !manager.Busy && !manager.IsAnonymous && !string.IsNullOrEmpty(manager.CloudUid),true,Application.identifier)){Status="BLOCKED";return;}
            try {if(Firebase.FirebaseApp.DefaultInstance.Options.ProjectId!=approvedStagingProject){Status="PROJECT_MISMATCH";return;}}catch(Exception){Status="PROJECT_READ_FAILED";return;}
            if(approvedProductIds==null){Status="CATALOG_INVALID";return;}
            var definitions=new List<ProductDefinition>(); var seen=new HashSet<string>(StringComparer.Ordinal);
            foreach(string id in approvedProductIds){var p=CommerceV106Policy.Product(id);if(p==null||!seen.Add(id)){Status="CATALOG_INVALID";return;} definitions.Add(new ProductDefinition(id,p.kind==CommerceKind.Subscription?ProductType.Subscription:ProductType.NonConsumable));}
            if(definitions.Count==0){Status="NO_APPROVED_PRODUCTS";return;}
            attempted=true;uid=manager.CloudUid;manager.Changed+=Changed;Status="CONNECTING";
            try {controller=UnityIAPServices.StoreController();controller.OnProductsFetched+=Products;controller.OnProductsFetchFailed+=ProductFailure;controller.OnPurchasePending+=Pending;controller.OnPurchasesFetched+=Purchases;controller.OnPurchasesFetchFailed+=PurchaseFailure;controller.OnStoreDisconnected+=Disconnected;controller.ProcessPendingOrdersOnPurchasesFetched(false);await controller.Connect();if(!Current())return;connected=true;fetching=true;controller.FetchProducts(definitions);}
            catch(Exception){fetching=false;Status="STORE_READ_FAILED";}
        }
        void Products(List<Product> p){if(!Current())return;fetching=false;ProductCount=p==null?0:p.Count;var rows=new List<string>();if(p!=null)foreach(var item in p)if(item!=null && CommerceV106Policy.Product(item.definition.id)!=null)rows.Add(item.definition.id+" / "+item.metadata.localizedPriceString);CatalogDisplay=rows.ToArray();Status="CATALOG_READ_ONLY";}
        void ProductFailure(ProductFetchFailed f){if(!Current())return;fetching=false;Status="CATALOG_FETCH_FAILED";}
        void Pending(PendingOrder o){if(!Current())return;PendingNotifications++;Status="PENDING_NOT_FULFILLED";}
        void Purchases(Orders o){if(!Current())return;fetching=false;RestoredConfirmed=o.ConfirmedOrders.Count;RestoredPending=o.PendingOrders.Count;RestoredDeferred=o.DeferredOrders.Count;Status="ORDERS_OBSERVED_NOT_GRANTED";}
        void PurchaseFailure(PurchasesFetchFailureDescription f){if(!Current())return;fetching=false;Status="RECOVERY_READ_FAILED";}
        void Disconnected(StoreConnectionFailureDescription f){connected=false;fetching=false;Status="DISCONNECTED";}
        [ContextMenu("Read existing orders (no restore grant)")]
        public void ReadOrders(){if(!Current()||!connected||fetching||ProductCount==0){Status="READ_BLOCKED";return;}try{fetching=true;controller.FetchPurchases();}catch(Exception){fetching=false;Status="RECOVERY_READ_FAILED";}}
        void OnDisable(){invalid=true;if(manager)manager.Changed-=Changed;if(controller!=null){controller.OnProductsFetched-=Products;controller.OnProductsFetchFailed-=ProductFailure;controller.OnPurchasePending-=Pending;controller.OnPurchasesFetched-=Purchases;controller.OnPurchasesFetchFailed-=PurchaseFailure;controller.OnStoreDisconnected-=Disconnected;}Status="CLOSED";}
#else
        public void ReadCatalog(){Status="ADAPTER_NOT_COMPILED";}
        public void ReadOrders(){Status="ADAPTER_NOT_COMPILED";}
#endif
    }
}
