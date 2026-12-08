using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectSpark.GlobalServices.Commerce
{
    public enum CommerceKind { Permanent, Subscription }
    public enum PreviewState { Locked, Pending, Active, Grace, CancelledActive, Expired, Revoked, Failed }
    [Serializable] public sealed class CommerceProduct
    {
        public string id, title, description, entitlement;
        public CommerceKind kind;
        public bool approved;
    }
    public static class SparkCommercePolicy
    {
        // This release is intentionally incapable of real financial operations.
        public static bool CanPurchase => false;
        public static bool CanGrantRealEntitlement => false;
        public static bool CanAcknowledge => false;
        public static bool CanRestoreReal => false;
        public static bool PreviewAccess(PreviewState state, long expiry, long now, CommerceKind kind)
        {
            if (kind == CommerceKind.Permanent) return state == PreviewState.Active;
            if (kind != CommerceKind.Subscription || expiry <= now || now < 0) return false;
            return state == PreviewState.Active || state == PreviewState.Grace || state == PreviewState.CancelledActive;
        }
        public static bool ValidCatalog(CommerceProduct[] products)
        {
            if (products == null || products.Length == 0 || products.Length > 64) return false;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var p in products)
            {
                if (p == null || string.IsNullOrWhiteSpace(p.title) || string.IsNullOrWhiteSpace(p.entitlement) ||
                    string.IsNullOrEmpty(p.id) || p.id.Length > 100 || !Enum.IsDefined(typeof(CommerceKind), p.kind) ||
                    !System.Text.RegularExpressions.Regex.IsMatch(p.id, @"\A[a-z0-9][a-z0-9_.]*\z") || !ids.Add(p.id)) return false;
            }
            return true;
        }
        public static CommerceProduct[] Defaults() => new[] {
            new CommerceProduct { id="spark_premium_monthly", title="SPARK PREMIUM / MONTHLY", description="Proposed membership. Benefits not yet approved.", entitlement="premium", kind=CommerceKind.Subscription },
            new CommerceProduct { id="spark_premium_yearly", title="SPARK PREMIUM / ANNUAL", description="Proposed annual membership. Benefits not yet approved.", entitlement="premium", kind=CommerceKind.Subscription },
            new CommerceProduct { id="spark_expansion_01", title="ENGINEERING EXPANSION", description="Future additional laboratory content. Scope pending.", entitlement="expansion_01", kind=CommerceKind.Permanent },
            new CommerceProduct { id="spark_cosmetic_pack_01", title="HOLOGRAPHIC COLLECTION", description="Proposed cosmetic collection. Contents pending.", entitlement="cosmetic_01", kind=CommerceKind.Permanent },
            new CommerceProduct { id="spark_ad_free", title="AD-FREE OPTION", description="Proposed optional ad removal. Policy pending V6.", entitlement="ad_free", kind=CommerceKind.Permanent }
        };
    }
}
