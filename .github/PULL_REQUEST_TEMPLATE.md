name: Pull request
description: Opens a pull request against main
body:
  - type: textarea
    id: what
    attributes:
      label: What does this change?
      description: What was added or changed, and why.
    validations:
      required: true

  - type: textarea
    id: issue
    attributes:
      label: Related issue
      placeholder: Closes #12

  - type: checkboxes
    id: checks
    attributes:
      label: Checklist
      options:
        - label: dotnet build is clean (0 warnings, 0 errors)
          required: true
        - label: dotnet test passes
          required: true
        - label: Coverage did not drop (.\test-coverage.ps1 -Threshold 50)
        - label: New behaviour is covered by a test
        - label: No contract test was weakened to make this pass
        - label: Any migration is committed
        - label: Anything I could not verify is stated below

  - type: textarea
    id: unverified
    attributes:
      label: Not verified
      description: |
        State honestly what you did not test. An honest "I could not run this part"
        is more useful than an unqualified "done".