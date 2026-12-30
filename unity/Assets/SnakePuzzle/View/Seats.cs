using UnityEngine;

namespace SnakePuzzle.View
{
    /// <summary>
    /// Wer sieht welchen Zeiger wie: Jeder Spieler sieht den eigenen kräftig, den des anderen fast durchsichtig.
    /// Dafür gibt es jeden Zeigerteil zweimal auf eigenen Ebenen, und jede Brille blendet zwei davon aus.
    /// Der Bildschirm zeigt beide kräftig.
    /// </summary>
    public static class Seats
    {
        /// <summary>Wie deutlich man den fremden Zeiger noch sieht.</summary>
        public const float Faint = 0.16f;
        private static Material _faint;

        public static int Own(int player) => 8 + player * 2;
        public static int Pale(int player) => 9 + player * 2;

        /// <summary>Alles außer dem blassen Doppel des eigenen und dem kräftigen Zeiger des anderen.</summary>
        public static int Mask(int player) => ~((1 << Pale(player)) | (1 << Own(1 - player)));
        public static int ScreenMask => ~((1 << Pale(0)) | (1 << Pale(1)));

        /// <summary>Den Zeigerteil dem Spieler zuordnen und sein blasses Doppel anlegen (oder nachziehen).</summary>
        public static void Share(Transform part, int player)
        {
            part.gameObject.layer = Own(player);
            var mesh = part.GetComponent<MeshFilter>().sharedMesh;
            var pale = part.Find("blass");
            if (pale)
            {
                pale.GetComponent<MeshFilter>().sharedMesh = mesh;
                return;
            }
            if (!_faint)
            {
                _faint = new Material(Art.Glow);
                _faint.SetColor("_Color", new Color(1, 1, 1, Faint));
            }
            pale = Art.Part("blass", part, mesh, default, _faint);
            pale.gameObject.layer = Pale(player);
        }
    }
}
