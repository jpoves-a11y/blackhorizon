using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Hud
{
    /// <summary>A small aircraft seen from above that shows which parts are damaged and which are gone, drawn from the data of the parts.</summary>
    internal static class DamagePicture
    {
        /// <summary>Points on the screen for one metre.</summary>
        private const double Scale = 3.1;
        /// <summary>A part with less of its strength than this shows that it has been hit. It turns red once one feels it, and the fuselage below that.</summary>
        private const double Hit = 0.98;
        private const double Badly = 0.6;

        public static void Draw(VectorCanvas canvas, AirframeDamage damage, double cx, double cy, double alpha, bool blink)
        {
            for (int i = 0; i < AirframeDamage.PartCount; i++)
            {
                var part = (AirframePart)i;
                PartConfig p = damage.Config(part);
                if (p == null)
                {
                    continue;
                }

                bool there = damage.Has(part);
                double health = damage.Health(part);
                // Wheels and panels only matter once they are missing, and an engine once it suffers.
                if (part >= AirframePart.NoseGear && there || part == AirframePart.Engine && health > Hit)
                {
                    continue;
                }

                AirframeZone? zone = AirframeDamage.ZoneOf(part);
                bool bad = zone.HasValue ? damage.Felt(zone.Value) > AirframeDamage.Noticed || !there : health < Badly;
                uint color = health >= Hit ? HudPalette.Muted : bad ? HudPalette.Danger : HudPalette.Caution;
                canvas.Color = VectorCanvas.WithAlpha(color, alpha * (there ? 0.8 : 1));
                double dx = p.to.y - p.from.y, dy = p.to.x - p.from.x, length = Math.Sqrt(dx * dx + dy * dy);
                double thick = part == AirframePart.Fin ? 0.22 : p.halfWidth;
                double nx = -dy / length * thick, ny = dx / length * thick;
                double x0 = cx + (p.from.y + nx) * Scale, y0 = cy + (p.from.x + ny) * Scale;
                double x1 = cx + (p.from.y - nx) * Scale, y1 = cy + (p.from.x - ny) * Scale;
                double x2 = cx + (p.to.y - nx) * Scale, y2 = cy + (p.to.x - ny) * Scale;
                double x3 = cx + (p.to.y + nx) * Scale, y3 = cy + (p.to.x + ny) * Scale;
                if (there)
                {
                    canvas.FillTriangle(x0, y0, x1, y1, x2, y2);
                    canvas.FillTriangle(x0, y0, x2, y2, x3, y3);
                }
                else if (blink)
                {
                    canvas.Width = 1.3;
                    canvas.Line(x0, y0, x1, y1);
                    canvas.Line(x1, y1, x2, y2);
                    canvas.Line(x2, y2, x3, y3);
                    canvas.Line(x3, y3, x0, y0);
                }
            }
        }
    }
}
