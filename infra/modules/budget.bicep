param baseName string
param amount int
param contactEmail string

resource budget 'Microsoft.Consumption/budgets@2023-11-01' = {
  name: '${baseName}-budget'
  properties: {
    category: 'Cost'
    amount: amount
    timeGrain: 'Monthly'
    timePeriod: {
      startDate: '2026-09-01T00:00:00Z'
      endDate: '2028-08-01T00:00:00Z'
    }
    notifications: {
      p25: {
        enabled: true
        operator: 'GreaterThanOrEqualTo'
        threshold: 25
        contactEmails: [contactEmail]
        thresholdType: 'Actual'
      }
      p50: {
        enabled: true
        operator: 'GreaterThanOrEqualTo'
        threshold: 50
        contactEmails: [contactEmail]
        thresholdType: 'Actual'
      }
      p75: {
        enabled: true
        operator: 'GreaterThanOrEqualTo'
        threshold: 75
        contactEmails: [contactEmail]
        thresholdType: 'Actual'
      }
      p90: {
        enabled: true
        operator: 'GreaterThanOrEqualTo'
        threshold: 90
        contactEmails: [contactEmail]
        thresholdType: 'Forecasted'
      }
    }
  }
}
