using UnityEngine;

namespace ProjectSpark.AdaptiveUI
{
    /// <summary>Geometry in a panel parent's local plane. No allocations or scene dependencies.</summary>
    public static class SparkAdaptiveGeometry
    {
        public const float ToolbarWidth = 352f, ToolbarHeight = 48f, ToolbarGap = 4f;
        public const float ResizeHeight = 44f, ResizeGap = 3f;
        public static bool Finite(float n) => !float.IsNaN(n) && !float.IsInfinity(n);
        public static bool Finite(Vector2 v) => Finite(v.x) && Finite(v.y);
        public static Vector2 Normalize(Vector2 p, Rect safe) => new Vector2(
            Mathf.Clamp01((p.x-safe.xMin)/Mathf.Max(.001f,safe.width)),
            Mathf.Clamp01((p.y-safe.yMin)/Mathf.Max(.001f,safe.height)));
        public static Vector2 Denormalize(Vector2 p, Rect safe) => new Vector2(
            Mathf.Lerp(safe.xMin,safe.xMax,p.x), Mathf.Lerp(safe.yMin,safe.yMax,p.y));
        // Chrome is authored outside the native panel so original controls are not covered.
        // Bounds are asymmetric vertically: the header is above, resize grip below.
        public static Rect RelativeBounds(Vector2 size, Vector2 scale, bool folded)
        {
            float x = Mathf.Max(size.x, ToolbarWidth)*scale.x*.5f;
            float bottom = (size.y*.5f+(folded?0f:ResizeHeight+ResizeGap))*scale.y;
            float top = (size.y*.5f+ToolbarHeight+ToolbarGap)*scale.y;
            return Rect.MinMaxRect(-x,-bottom,x,top);
        }
        public static float FitZoom(Vector2 size, Vector2 baseScale, Rect safe, bool folded,
            float minimum, float maximum, float requested)
        {
            var unit = RelativeBounds(size,baseScale,folded);
            float fit=Mathf.Min(safe.width/Mathf.Max(1,unit.width),safe.height/Mathf.Max(1,unit.height));
            // A small safe area may force a zoom below the preferred minimum; never force clipping.
            return Mathf.Max(.001f,Mathf.Min(Mathf.Clamp(requested,minimum,maximum),fit));
        }
        public static Vector2 ClampCenter(Vector2 center, Rect relative, Rect safe)
        {
            float minX=safe.xMin-relative.xMin, maxX=safe.xMax-relative.xMax;
            float minY=safe.yMin-relative.yMin, maxY=safe.yMax-relative.yMax;
            return new Vector2(minX<=maxX?Mathf.Clamp(center.x,minX,maxX):(minX+maxX)*.5f,
                minY<=maxY?Mathf.Clamp(center.y,minY,maxY):(minY+maxY)*.5f);
        }
        public static Vector2 Snap(Vector2 center, Rect relative, Rect safe, float threshold, bool force)
        {
            Vector2 p=ClampCenter(center,relative,safe);
            float l=p.x+relative.xMin-safe.xMin, r=safe.xMax-p.x-relative.xMax;
            float b=p.y+relative.yMin-safe.yMin, t=safe.yMax-p.y-relative.yMax;
            float nearest=Mathf.Min(Mathf.Min(l,r),Mathf.Min(b,t));
            if (!force && nearest>threshold) return p;
            if(nearest==l)p.x-=l;else if(nearest==r)p.x+=r;else if(nearest==b)p.y-=b;else p.y+=t;
            return ClampCenter(p,relative,safe);
        }
        public static float Blend(float dt,float time) => 1f-Mathf.Exp(-Mathf.Max(0,dt)/Mathf.Max(.005f,time));
    }
}
