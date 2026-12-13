using System;
using System.Windows;
using System.Windows.Media;

namespace XerifeDock
{
    /// <summary>
    /// Papéis de parede da ponte pênsil sobre a baía (inspirados no macOS Golden Gate), desenhados por código:
    /// 0 = Dia, 1 = Pôr do Sol, 2 = Fim de Tarde (com neblina), 3 = Noite (estrelas e luzes da ponte).
    /// No modo "por horário" eles se revezam conforme a hora do dia.
    /// </summary>
    public static partial class WallpaperPack2
    {
        class BridgeLook
        {
            public string[] Sky; public string Sun; public double SunX, SunY, SunR, SunGlow; public bool SunDisk;
            public string Hills, Hills2, Water1, Water2, Bridge, BridgeHi, Fore, Fog; public double FogA;
            public bool Night;
        }

        static BridgeLook Look(int phase)
        {
            switch (phase)
            {
                case 0: return new BridgeLook { Sky = new[] { "#2F6FC4", "#6FA9E6", "#B9DAF4", "#E6F0F6" }, Sun = "#FFF6DA", SunX = 0.80, SunY = 0.16, SunR = 0.05, SunGlow = 0.75,
                    Hills = "#7D95AE", Hills2 = "#5F7A93", Water1 = "#3F7FB0", Water2 = "#173F66", Bridge = "#C2402F", BridgeHi = "#E8654A", Fore = "#24382E", Fog = "#FFFFFF", FogA = 0.55 };
                case 1: return new BridgeLook { Sky = new[] { "#24275E", "#7A3F78", "#D96A5E", "#F7A04B", "#FFD688" }, Sun = "#FFE2A0", SunX = 0.60, SunY = 0.585, SunR = 0.042, SunGlow = 1.0, SunDisk = true,
                    Hills = "#5A3450", Hills2 = "#43263F", Water1 = "#8A4A4E", Water2 = "#1C1430", Bridge = "#3B1B22", BridgeHi = "#C0503A", Fore = "#160D18", Fog = "#FFC9A0", FogA = 0.0 };
                case 2: return new BridgeLook { Sky = new[] { "#141C45", "#3C3A78", "#8A5A96", "#E39AAE", "#F6C9B8" }, Sun = "#FFC2B0", SunX = 0.30, SunY = 0.62, SunR = 0.0, SunGlow = 0.55,
                    Hills = "#4A4270", Hills2 = "#353158", Water1 = "#5A4E80", Water2 = "#121634", Bridge = "#6E2A30", BridgeHi = "#B24A48", Fore = "#0F0E1E", Fog = "#F3D2E0", FogA = 0.6 };
                default: return new BridgeLook { Sky = new[] { "#03061A", "#0A1335", "#172654", "#2A3A6A" }, Sun = "#DCE6FF", SunX = 0.17, SunY = 0.18, SunR = 0.03, SunGlow = 0.45, SunDisk = true,
                    Hills = "#141B36", Hills2 = "#0D1229", Water1 = "#0E1838", Water2 = "#03050F", Bridge = "#1E1218", BridgeHi = "#6A2A22", Fore = "#04050C", Fog = "#8090C0", FogA = 0.0, Night = true };
            }
        }

        // geometria da ponte (frações da tela)
        const double DeckY = 0.585, HorizonY = 0.615, TowerTop = 0.255, TowerBase = 0.655;
        static readonly double[] TowerX = { 0.285, 0.735 };

        /// <summary>Altura (fração) do cabo principal no ponto x (fração).</summary>
        static double CableY(double x)
        {
            double top = TowerTop + 0.012, low = DeckY - 0.018, l = TowerX[0], r = TowerX[1];
            if (x >= l && x <= r) { double u = (x - (l + r) / 2) / ((r - l) / 2); return low + (top - low) * u * u; }
            // vãos laterais: descem da torre até a ponta, com leve barriga
            double edge = x < l ? -0.03 : 1.03, tx = x < l ? l : r;
            double t = (x - tx) / (edge - tx);
            double end = DeckY - 0.006;
            return top + (end - top) * t + 0.035 * t * (1 - t);
        }

        public static void RenderBridge(int phase, int w, int h, out System.Windows.Media.Imaging.BitmapSource soft, out Action<DrawingContext> sharp)
        {
            var L = Look(phase);
            double m = Math.Min(w, h), px = w / 3840.0;
            soft = Soft(w, h, 0.02, (dc, lw, lh) =>
            {
                // céu
                dc.DrawRectangle(Lin(90, L.Sky), null, new Rect(0, 0, lw, lh * HorizonY + 2));
                dc.DrawEllipse(Glow(C(L.Sun), L.SunGlow), null, new Point(lw * L.SunX, lh * L.SunY), lw * 0.45, lh * 0.5);
                if (phase == 1) dc.DrawEllipse(Glow(C("#FF8A3D"), 0.6), null, new Point(lw * L.SunX, lh * HorizonY), lw * 0.7, lh * 0.18);
                // nuvens finas
                var rnd = new Random(7 + phase);
                for (int i = 0; i < 9; i++)
                {
                    double cy = lh * (0.12 + rnd.NextDouble() * 0.36), cx = lw * rnd.NextDouble();
                    var cc = phase == 3 ? A(C("#8090C0"), 0.10) : phase == 0 ? A(Colors.White, 0.45) : A(C("#FFD0B0"), 0.35);
                    dc.DrawEllipse(Glow(cc, cc.A / 255.0 * 1.6), null, new Point(cx, cy), lw * (0.14 + rnd.NextDouble() * 0.2), lh * (0.012 + rnd.NextDouble() * 0.016));
                }
                // morros ao fundo
                dc.DrawGeometry(new SolidColorBrush(C(L.Hills)), null, Hill(lw, lh, HorizonY - 0.045, 0.02, 0.8 + phase, 0.9));
                dc.DrawGeometry(new SolidColorBrush(C(L.Hills2)), null, Hill(lw, lh, HorizonY - 0.018, 0.012, 2.1 + phase, 1.7));
                // água
                dc.DrawRectangle(new LinearGradientBrush(C(L.Water1), C(L.Water2), 90), null, new Rect(0, lh * HorizonY, lw, lh * (1 - HorizonY) + 2));
                // reflexo do sol / da lua
                if (L.SunGlow > 0)
                {
                    var col = new RadialGradientBrush { Center = new Point(0.5, 0), GradientOrigin = new Point(0.5, 0), RadiusX = 0.5, RadiusY = 1 };
                    col.GradientStops.Add(new GradientStop(A(C(L.Sun), phase == 3 ? 0.35 : 0.8), 0));
                    col.GradientStops.Add(new GradientStop(A(C(L.Sun), 0), 1));
                    dc.DrawRectangle(col, null, new Rect(lw * (L.SunX - 0.06), lh * HorizonY, lw * 0.12, lh * (1 - HorizonY)));
                }
                // reflexo desfocado das torres
                foreach (var tx in TowerX)
                    dc.DrawRectangle(new LinearGradientBrush(A(C(L.Bridge), 0.55), A(C(L.Bridge), 0), 90), null, new Rect(lw * (tx - 0.014), lh * HorizonY, lw * 0.028, lh * 0.25));
                // neblina baixa
                if (L.FogA > 0)
                {
                    var fr = new Random(31 + phase);
                    for (int i = 0; i < 26; i++)
                    {
                        double fx = lw * fr.NextDouble(), fy = lh * (DeckY + 0.02 + fr.NextDouble() * 0.06);
                        dc.DrawEllipse(Glow(C(L.Fog), L.FogA * (0.35 + fr.NextDouble() * 0.3)), null, new Point(fx, fy), lw * (0.10 + fr.NextDouble() * 0.18), lh * (0.025 + fr.NextDouble() * 0.03));
                    }
                }
            });

            sharp = dc =>
            {
                var rnd = new Random(11 + phase);
                if (L.Night)
                {
                    for (int i = 0; i < 520; i++)
                    {
                        double sx = rnd.NextDouble() * w, sy = rnd.NextDouble() * h * (HorizonY - 0.08), r = (0.5 + rnd.NextDouble() * 1.3) * px * 1.6;
                        dc.DrawEllipse(new SolidColorBrush(A(Colors.White, 0.25 + rnd.NextDouble() * 0.6)), null, new Point(sx, sy), r, r);
                    }
                    // lua
                    dc.DrawEllipse(new SolidColorBrush(C("#F2F5FF")), null, new Point(w * L.SunX, h * L.SunY), m * L.SunR, m * L.SunR);
                    dc.DrawEllipse(new SolidColorBrush(A(C("#C8D2F0"), 0.5)), null, new Point(w * L.SunX + m * 0.008, h * L.SunY - m * 0.006), m * 0.008, m * 0.008);
                    // luzes da cidade na outra margem
                    for (int i = 0; i < 260; i++)
                    {
                        double cx = rnd.NextDouble() * w, cy = h * (HorizonY - 0.004 - rnd.NextDouble() * 0.02);
                        var c = rnd.NextDouble() < 0.7 ? C("#FFD18A") : C("#BFD8FF");
                        dc.DrawEllipse(new SolidColorBrush(A(c, 0.5 + rnd.NextDouble() * 0.5)), null, new Point(cx, cy), px * 1.6, px * 1.6);
                    }
                }
                else if (L.SunDisk)
                {
                    // sol encostando no horizonte (cortado pela linha d'água)
                    dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, h * HorizonY)));
                    dc.DrawEllipse(new RadialGradientBrush(C("#FFF4D0"), C(L.Sun)), null, new Point(w * L.SunX, h * L.SunY), m * L.SunR, m * L.SunR);
                    dc.Pop();
                }

                // brilhos na água
                for (int i = 0; i < 420; i++)
                {
                    double y = h * (HorizonY + 0.004 + Math.Pow(rnd.NextDouble(), 1.6) * (1 - HorizonY));
                    double spread = 0.05 + (y / h - HorizonY) * 0.6;
                    double x = w * (L.SunX + (rnd.NextDouble() - 0.5) * spread * 2);
                    double len = px * (8 + rnd.NextDouble() * 40) * (0.4 + (y / h - HorizonY) * 3);
                    var c = L.Night ? (rnd.NextDouble() < 0.5 ? C("#FFD18A") : C("#E6ECFF")) : C(L.Sun);
                    double a = (L.Night ? 0.25 : 0.35) * (1 - Math.Abs(x / w - L.SunX) / Math.Max(0.01, spread));
                    if (a > 0.02) dc.DrawLine(new Pen(new SolidColorBrush(A(c, a)), px * 2.2), new Point(x - len / 2, y), new Point(x + len / 2, y));
                }

                var steel = new LinearGradientBrush(C(L.BridgeHi), C(L.Bridge), 90);
                var steelSolid = new SolidColorBrush(C(L.Bridge));
                // tirantes (cabos verticais)
                var hanger = new Pen(new SolidColorBrush(A(C(L.Bridge), L.Night ? 0.7 : 0.85)), Math.Max(1, px * 2.2));
                for (double x = -0.03; x <= 1.03; x += 0.0065)
                {
                    bool nearTower = Math.Abs(x - TowerX[0]) < 0.016 || Math.Abs(x - TowerX[1]) < 0.016;
                    if (nearTower) continue;
                    dc.DrawLine(hanger, new Point(w * x, h * CableY(x)), new Point(w * x, h * DeckY));
                }
                // cabo principal
                var cable = new StreamGeometry();
                using (var c = cable.Open())
                {
                    for (int i = 0; i <= 600; i++)
                    {
                        double x = -0.03 + 1.06 * i / 600.0;
                        var p = new Point(w * x, h * CableY(x));
                        if (i == 0) c.BeginFigure(p, false, false); else c.LineTo(p, true, true);
                    }
                }
                cable.Freeze();
                dc.DrawGeometry(null, new Pen(steelSolid, px * 9) { LineJoin = PenLineJoin.Round }, cable);
                // tabuleiro (pista) com treliça
                double deckT = h * 0.012;
                dc.DrawRectangle(steel, null, new Rect(-w * 0.03, h * DeckY, w * 1.06, deckT));
                dc.DrawRectangle(new SolidColorBrush(A(Colors.Black, 0.25)), null, new Rect(-w * 0.03, h * DeckY + deckT * 0.65, w * 1.06, deckT * 0.35));
                var truss = new Pen(new SolidColorBrush(A(C(L.Bridge), 0.9)), px * 2);
                for (double x = -0.03; x < 1.03; x += 0.004)
                    dc.DrawLine(truss, new Point(w * x, h * DeckY + deckT), new Point(w * (x + 0.002), h * DeckY + deckT * 1.6));
                dc.DrawRectangle(steelSolid, null, new Rect(-w * 0.03, h * DeckY + deckT * 1.55, w * 1.06, px * 4));

                // torres (art déco: duas pernas, travessas e degraus que afinam para cima)
                foreach (var tx in TowerX)
                {
                    double baseW = w * 0.030, topW = w * 0.024, legW = w * 0.0078;
                    double yTop = h * TowerTop, yBase = h * TowerBase;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var leg = new StreamGeometry();
                        using (var c = leg.Open())
                        {
                            double xb = w * tx + side * (baseW / 2 - legW / 2), xt = w * tx + side * (topW / 2 - legW / 2);
                            c.BeginFigure(new Point(xb - legW / 2, yBase), true, true);
                            c.LineTo(new Point(xt - legW * 0.42, yTop), true, true);
                            c.LineTo(new Point(xt + legW * 0.42, yTop), true, true);
                            c.LineTo(new Point(xb + legW / 2, yBase), true, true);
                        }
                        leg.Freeze();
                        dc.DrawGeometry(steel, null, leg);
                        // degraus (recuos) na perna
                        for (int k = 1; k <= 3; k++)
                        {
                            double fy = yTop + (yBase - yTop) * (0.18 * k);
                            double fx = w * tx + side * (topW / 2 - legW / 2 + (baseW - topW) / 2 * (0.18 * k));
                            dc.DrawRectangle(new SolidColorBrush(A(Colors.Black, 0.22)), null, new Rect(fx - legW * 0.5, fy, legW, px * 5));
                        }
                    }
                    // travessas (portais) acima da pista e no topo
                    foreach (var f in new[] { 0.0, 0.16, 0.36, 0.58 })
                    {
                        double y = yTop + (h * DeckY - yTop) * f;
                        double half = (topW + (baseW - topW) * ((y - yTop) / (yBase - yTop))) / 2;
                        double th = f == 0 ? h * 0.014 : h * 0.008;
                        dc.DrawRectangle(steel, null, new Rect(w * tx - half, y, half * 2, th));
                    }
                    // luz de aviação no topo
                    if (L.Night || phase == 2)
                    {
                        dc.DrawEllipse(new RadialGradientBrush(A(C("#FF3B30"), 0.9), A(C("#FF3B30"), 0)), null, new Point(w * tx, yTop - px * 6), px * 22, px * 22);
                        dc.DrawEllipse(new SolidColorBrush(C("#FF6B5E")), null, new Point(w * tx, yTop - px * 6), px * 4, px * 4);
                    }
                }

                // luzes da pista (noite / fim de tarde)
                if (L.Night || phase == 2)
                {
                    double a = L.Night ? 1 : 0.6;
                    for (double x = -0.02; x < 1.02; x += 0.011)
                    {
                        var p = new Point(w * x, h * DeckY - px * 3);
                        dc.DrawEllipse(new RadialGradientBrush(A(C("#FFC46B"), 0.8 * a), A(C("#FFC46B"), 0)), null, p, px * 16, px * 16);
                        dc.DrawEllipse(new SolidColorBrush(A(C("#FFE3A8"), a)), null, p, px * 3, px * 3);
                    }
                    if (L.Night)
                        for (double x = -0.02; x < 1.02; x += 0.018)
                            dc.DrawEllipse(new SolidColorBrush(A(C("#FFF2D8"), 0.75)), null, new Point(w * x, h * CableY(x)), px * 2.4, px * 2.4);
                }

                // morro em primeiro plano (o mirante)
                var fore = new StreamGeometry();
                using (var c = fore.Open())
                {
                    c.BeginFigure(new Point(-10, h + 10), true, true);
                    c.LineTo(new Point(-10, h * 0.74), true, false);
                    c.BezierTo(new Point(w * 0.10, h * 0.70), new Point(w * 0.20, h * 0.78), new Point(w * 0.30, h * 0.86), true, true);
                    c.BezierTo(new Point(w * 0.38, h * 0.92), new Point(w * 0.46, h * 0.97), new Point(w * 0.56, h + 10), true, true);
                }
                fore.Freeze();
                dc.DrawGeometry(new LinearGradientBrush(A(C(L.Fore), 0.96), C(L.Fore), 90), null, fore);
                // neblina passando na frente das bases das torres
                if (L.FogA > 0)
                {
                    var fog = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
                    fog.GradientStops.Add(new GradientStop(A(C(L.Fog), 0), 0));
                    fog.GradientStops.Add(new GradientStop(A(C(L.Fog), L.FogA * 0.55), 0.5));
                    fog.GradientStops.Add(new GradientStop(A(C(L.Fog), 0), 1));
                    dc.DrawRectangle(fog, null, new Rect(0, h * (DeckY + 0.01), w, h * 0.09));
                }
            };
        }
    }
}
