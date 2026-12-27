using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Kaaranam.TestApp.Pages;

public sealed class ContactModel : PageModel
{
    public IActionResult OnPost(Order order) => ModelState.IsValid ? Page() : BadRequest(ModelState);
}
