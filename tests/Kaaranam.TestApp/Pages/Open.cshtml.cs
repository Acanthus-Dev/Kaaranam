using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Kaaranam.TestApp.Pages;

[IgnoreAntiforgeryToken]
public sealed class OpenModel : PageModel
{
    public IActionResult OnPost(Order order) => ModelState.IsValid ? Page() : BadRequest(ModelState);
}
