# Phase 2: Property, parties and occupancy
Needs: Phase 1. Gate: a manager registers a building with units and renters.

## P2-T1 Property structure
Properties, buildings (with building type), floors, units (with use); codes unique in their parent; unit status changes only through named transitions; images raster only. Publish read-only unit queries in Property.Contracts for Utility.

## P2-T2 Parties (people and companies)
Individual and company profiles, TIN unique per organization when given, identity documents through Documents, optional login account limited to own data.

## P2-T4 Ownership, occupancy and billing responsibility (before P2-T3)
1. UnitParty: unit, party, role (owner, renter, resident), start and end dates, number of occupants.
2. Billing responsibility per unit and charge type, with effective date; no lease required.
3. Condominium committee role limited to its building.
Tests: owner without lease, different payers by charge type, change of owner mid-month, committee cannot see other buildings. Confirm the split and rounding rule before asserting a mid-period amount.

## P2-T3 Screens and import
List, detail and edit screens in both languages; spreadsheet import with preview, row errors and no partial commit.
