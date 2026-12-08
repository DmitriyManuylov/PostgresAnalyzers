using Google.Protobuf.WellKnownTypes;
using PgQuery;
using PgQueryAnalyzerLib.AnalyzeContext;
using PgQueryAnalyzerLib.GenericWalkers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PgQuery.AnalyzerLib.GenericWalkers.WalkerBase
{
    public abstract partial class GenericPgTreeWalkerBase
    {
        private void VisitTypeCast(TypeCast typeCast, StmtsProcessingContext context)
        {

            ArgumentNullException.ThrowIfNull(typeCast);

            var node = context.PgGenericNodes.Peek();

            node.LocationStart = typeCast.Location;
            node.LocationEnd = context.ScanTokens.TryGetValue(node.LocationStart, out var value) ? value.End : node.LocationStart;

            context.PgTreeWalker.ProcessTypeCast_DirectTraversal(node);

            foreach (var typename in typeCast.TypeName.Names)
                VisitExpr(typename, context);

            foreach (var typemod in typeCast.TypeName.Typmods)
                VisitExpr(typemod, context);

            VisitExpr(typeCast.Arg, context);

            context.PgTreeWalker.ProcessTypeCast_ReverseTraversal(node);
        }
    }
}
