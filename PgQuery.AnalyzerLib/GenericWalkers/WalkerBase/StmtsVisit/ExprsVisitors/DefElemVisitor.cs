using PgQueryAnalyzerLib.AnalyzeContext;

namespace PgQuery.AnalyzerLib.GenericWalkers.WalkerBase
{
    public abstract partial class GenericPgTreeWalkerBase
    {
        private void VisitDefElem(DefElem defElem, StmtsProcessingContext context)
        {
            ArgumentNullException.ThrowIfNull(defElem);

            var node = context.PgGenericNodes.Peek();

            node.LocationStart = defElem.Location;
            node.LocationEnd = context.ScanTokens.TryGetValue(node.LocationStart, out var value) ? value.End : node.LocationStart;

            switch (defElem.Defname)
            {
                case "as":
                    var text = defElem.Arg.List.Items.First().String.Sval;
                    break;

                case "language":

                    break;
            }
        }
    }
}
