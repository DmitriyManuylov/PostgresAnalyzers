using Google.Protobuf.WellKnownTypes;
using PgQuery;
using PgQueryAnalyzerLib.AnalyzeContext;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PgQuery.AnalyzerLib.GenericWalkers.WalkerBase
{
    public abstract partial class GenericPgTreeWalkerBase
    {
        private void VisitNullIfExpr(NullIfExpr nullIfExpr, StmtsProcessingContext context)
        {
            ArgumentNullException.ThrowIfNull(nullIfExpr);

            var node = context.PgGenericNodes.Peek();

            node.LocationStart = nullIfExpr.Location;
            node.LocationEnd = context.ScanTokens.TryGetValue(node.LocationStart, out var value) ? value.End : node.LocationStart;

            context.PgTreeWalker.ProcessNullIfExpr_DirectTraversal(node);

            if (nullIfExpr.Xpr is not null)
            {
                VisitExpr(nullIfExpr.Xpr, context);
            }

            if (nullIfExpr.Args is not null)
            {
                foreach (var arg in nullIfExpr.Args)
                {
                    VisitExpr(arg, context);
                }
            }

            context.PgTreeWalker.ProcessNullIfExpr_ReverseTraversal(node);
        }
    }
}
