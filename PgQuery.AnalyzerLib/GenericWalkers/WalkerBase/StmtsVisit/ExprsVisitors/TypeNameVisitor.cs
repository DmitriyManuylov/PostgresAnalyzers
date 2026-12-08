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
        private void VisitTypeName(TypeName typeName, StmtsProcessingContext context)
        {

            ArgumentNullException.ThrowIfNull(typeName);

            var node = context.PgGenericNodes.Peek();

            context.PgTreeWalker.ProcessTypeCast_DirectTraversal(node);

            foreach (var typename in typeName.Names)
                VisitExpr(typename, context);

            foreach (var typemod in typeName.Typmods)
                VisitExpr(typemod, context);

            context.PgTreeWalker.ProcessTypeCast_ReverseTraversal(node);
        }
    }
}
