using Spre.Domain;

var organization = Guid.NewGuid();
var otherOrganization = Guid.NewGuid();
var admin = new Member(Guid.NewGuid(), organization, "ceo", MemberRole.Administrator, MemberState.Active);
var outsider = new Member(Guid.NewGuid(), otherOrganization, "other", MemberRole.Administrator, MemberState.Active);
var directory = new OrganizationDirectory();
directory.AddExistingMember(admin);
directory.AddExistingMember(outsider);

var employee = directory.AddEmployee(admin, " Alice ");
Check(employee.Username == "alice" && employee.State == MemberState.Invited, "onboarding identity");
Throws<InvalidOperationException>(() => directory.AddEmployee(admin, "ALICE"), "duplicate username");
Throws<UnauthorizedAccessException>(() => directory.AddEmployee(outsider with { Id = employee.Id }, "intruder"), "role spoof");

employee = directory.SetState(admin, employee, MemberState.Active);
var credential = directory.AddCredential(employee, "example.test", "synthetic-account");
Check(credential.State == CredentialState.Pending, "pending registration");
Throws<UnauthorizedAccessException>(() => directory.Assign(employee, credential, employee), "employee cannot assign");
credential = directory.SetCredentialState(admin, credential, CredentialState.Active);
directory.Assign(admin, credential, employee);
Check(directory.CanUse(employee, credential), "assigned active credential");
Throws<UnauthorizedAccessException>(() => directory.Assign(outsider, credential, outsider), "cross organization assignment");

employee = directory.ChangeUsername(employee, employee, "alice-new");
Check(directory.CanUse(employee, credential), "username change preserves assignment");
directory.Unassign(admin, credential, employee);
Check(!directory.CanUse(employee, credential), "revocation blocks use");
directory.Assign(admin, credential, employee);
credential = directory.SetCredentialState(admin, credential, CredentialState.Disabled);
Check(!directory.CanUse(employee, credential) && !directory.CanUse(admin, credential), "global disable blocks use");
credential = directory.SetCredentialState(admin, credential, CredentialState.Active);
employee = directory.SetState(admin, employee, MemberState.Suspended);
Check(!directory.CanUse(employee, credential), "suspension blocks use");
Throws<InvalidOperationException>(() => directory.SetState(admin, admin, MemberState.Removed), "last admin protection");
employee = directory.SetState(admin, employee, MemberState.Removed);
Check(directory.Assignments.Count == 0, "removal clears assignments without deleting credential");
Console.WriteLine("SPRE domain checks passed (12 assertions).");

static void Check(bool condition, string description)
{
    if (!condition) throw new Exception($"Failed: {description}");
}

static void Throws<T>(Action action, string description) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new Exception($"Failed: {description}");
}
