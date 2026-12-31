namespace TwelveLegions.Server;

internal static partial class L12RankedBotStrategy
{
    // Training samples and search leaves use the same seat-relative representation.
    internal readonly record struct Side(int Hp, int Hand, int Units, int Troops, int Morale,
        int Covered, int Relic, int Largest)
    {
        internal static Side From(L12GameSnapshot view, bool own)
        {
            dynamic player = view.Players[own ? view.You : 1-view.You];
            var field = (object?[][])player.field;
            int units=0, troops=0, covered=0, largest=0;
            foreach (var row in field)
            foreach (var slot in row)
            {
                if (slot is null) continue;
                if (slot is not L12CardInstance card || card.Hidden) { covered++; continue; }
                if (card.CardType!="legion" || card.IsMasterLegion) continue;
                units++;
                troops+=card.CurrentTroops;
                largest=Math.Max(largest,card.CurrentTroops);
            }
            int hand=own ? ((L12CardInstance[])player.hand).Length : (int)player.handCount;
            return new((int)player.master.Hp,hand,units,troops,((object[])player.morale).Length,
                covered,player.Relic is null ? 0 : 1,largest);
        }
    }

    internal readonly record struct Position(Side Self, Side Other)
    {
        internal const int Width=14;
        internal static Position From(L12GameSnapshot view) => new(Side.From(view,true),Side.From(view,false));

        internal void Encode(Span<double> x)
        {
            x[0]=1;
            x[1]=Self.Hp-Other.Hp;
            x[2]=Self.Hand-Other.Hand;
            x[3]=Self.Units-Other.Units;
            x[4]=(Self.Troops-Other.Troops)/1000d;
            x[5]=Math.Min(Self.Morale,8)-Math.Min(Other.Morale,8);
            x[6]=Self.Covered-Other.Covered;
            x[7]=Self.Relic-Other.Relic;
            x[8]=(Self.Largest-Other.Largest)/1000d;
            x[9]=Math.Min(Self.Hp,3)-Math.Min(Other.Hp,3);
            x[10]=Math.Min(Self.Hand,2)-Math.Min(Other.Hand,2);
            x[11]=Math.Min(Self.Units,1)-Math.Min(Other.Units,1);
            x[12]=Math.Max(0,1+Other.Units-Self.Hp);
            x[13]=Math.Max(0,1+Self.Units-Other.Hp);
        }

        internal double Score(double[] coefficients)
        {
            if (Self.Hp<=0) return -100;
            if (Other.Hp<=0) return 100;
            Span<double> x=stackalloc double[Width];
            Encode(x);
            double score=0;
            for (int i=0;i<Width;i++) score+=coefficients[i]*x[i];
            return Math.Clamp(score,-40,40);
        }
    }
}
