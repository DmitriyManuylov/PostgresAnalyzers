using Google.Protobuf.WellKnownTypes;
using PgQuery;
using PgQueryAnalyzerLib.AnalyzeContext;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace PgQuery.AnalyzerLib.GenericWalkers.WalkerBase
{
    public abstract partial class GenericPgTreeWalkerBase
    {
        private void VisitCoalesceExpr(CoalesceExpr coalesceExpr, StmtsProcessingContext context)
        {
            ArgumentNullException.ThrowIfNull(coalesceExpr);

            var node = context.PgGenericNodes.Peek();

            node.LocationStart = coalesceExpr.Location;
            node.LocationEnd = context.ScanTokens.TryGetValue(node.LocationStart, out var value) ? value.End : node.LocationStart;

            context.PgTreeWalker.ProcessCoalesceExpr_DirectTraversal(node);

            if(coalesceExpr.Xpr is not null)
            {
                VisitExpr(coalesceExpr.Xpr, context);
            }

            if (coalesceExpr.Args is not null)
            {
                foreach (var arg in coalesceExpr.Args)
                {
                    VisitExpr(arg, context);
                }
            }

            context.PgTreeWalker.ProcessCoalesceExpr_ReverseTraversal(node);
        }
    }
}
