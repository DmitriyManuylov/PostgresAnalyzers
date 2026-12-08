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
        private void VisitSubLink(SubLink subLink, StmtsProcessingContext context)
        {
            ArgumentNullException.ThrowIfNull(subLink);

            var node = context.PgGenericNodes.Peek();

            node.LocationStart = subLink.Location;
            node.LocationEnd = context.ScanTokens.TryGetValue(node.LocationStart, out var value) ? value.End : node.LocationStart;

            context.PgTreeWalker.ProcessSubLink_DirectTraversal(node);

            if(subLink.Xpr is not null)
            {
                VisitExpr(subLink.Xpr, context);
            }

            if(subLink.Subselect is not null)
            {
                VisitExpr(subLink.Subselect, context);
            }

            if(subLink.Testexpr is not null)
            {
                VisitExpr(subLink.Testexpr, context);
            }

            context.PgTreeWalker.ProcessSubLink_ReverseTraversal(node);
        }
    }
}
